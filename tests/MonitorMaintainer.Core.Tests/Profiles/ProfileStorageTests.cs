using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Tests.Profiles;

public class ProfileStorageTests
{
    private static readonly AppPaths Paths = new(@"C:\daten\mm");
    private static readonly MonitorRef Aoc = new(@"\\?\DISPLAY#AOC2702#1", "AOC2702", "Q27G2SG4");

    private readonly MockFileSystem _fs = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 18, 30, 5, TimeSpan.Zero));

    private static Profile Named(string name) => new()
    {
        Name = name,
        Displays = [new ProfileDisplay(Aoc, 2560, 1440, 120, 0, 0, true) { Hdr = false, ScalePercent = 125, Color = new NvidiaColorSettings(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb) { DriverDefault = true } }],
        Audio = new AudioTarget("{id}", "Lautsprecher"),
    };

    private ProfileStore Store => new(Paths, _fs, _time);

    [Fact]
    public void Store_roundtrips_profiles_with_every_setting()
    {
        Store.Save([Named("Monitore"), Named("TV")]);

        var loaded = Store.Load();

        loaded.Warning.ShouldBeNull();
        loaded.Profiles.Select(p => p.Name).ShouldBe(["Monitore", "TV"]);
        loaded.Profiles[0].Displays.ShouldBe(Named("x").Displays);
        loaded.Profiles[0].Audio.ShouldBe(new AudioTarget("{id}", "Lautsprecher"));
        _fs.File.ReadAllText(Paths.ProfilesFile).ShouldContain("\"schemaVersion\": 1");
        _fs.File.ReadAllText(Paths.ProfilesFile).ShouldContain("\"range\": \"full\"");
    }

    [Fact]
    public void Missing_file_means_no_profiles()
    {
        Store.Load().ShouldBe(new ProfileLoadResult([], null), new ProfileLoadComparer());
    }

    [Fact]
    public void Damaged_file_is_moved_aside_with_a_warning()
    {
        _fs.AddFile(Paths.ProfilesFile, new MockFileData("{ kaputt"));

        var loaded = Store.Load();

        loaded.Profiles.ShouldBeEmpty();
        loaded.Warning.ShouldBe("Die Profil-Datei war beschädigt und wurde nach profiles.json.defekt-20261220-183005 verschoben.");
        _fs.File.Exists(Paths.ProfilesFile).ShouldBeFalse();
    }

    [Fact]
    public void File_of_a_newer_app_version_is_not_touched()
    {
        _fs.AddFile(Paths.ProfilesFile, new MockFileData("""{ "schemaVersion": 2, "profiles": [] }"""));

        Store.Load().Warning.ShouldBe("Die Profil-Datei stammt von einer neueren Version der App und wird nicht verändert.");
    }

    [Fact]
    public void Profiles_without_name_or_list_are_ignored()
    {
        _fs.AddFile(Paths.ProfilesFile, new MockFileData("""{ "schemaVersion": 1, "profiles": [ { "name": " " }, { "name": "TV" } ] }"""));
        Store.Load().Profiles.Select(p => p.Name).ShouldBe(["TV"]);

        _fs.File.WriteAllText(Paths.ProfilesFile, """{ "schemaVersion": 1 }""");
        Store.Load().Profiles.ShouldBeEmpty();
        Should.Throw<ArgumentNullException>(() => Store.Save(null!));
    }

    [Fact]
    public void Atomic_write_keeps_a_backup_of_the_previous_file()
    {
        JsonFile.WriteAtomic(_fs, Paths.SettingsFile, new { a = 1 });
        JsonFile.WriteAtomic(_fs, Paths.SettingsFile, new { a = 2 });

        _fs.File.ReadAllText(Paths.SettingsFile).ShouldContain("2");
        _fs.File.ReadAllText(Paths.SettingsFile + ".bak").ShouldContain("1");
        _fs.File.Exists(Paths.SettingsFile + ".tmp").ShouldBeFalse();
    }

    [Fact]
    public void Json_helpers_require_a_file_system_and_delete_quietly()
    {
        JsonFile.WriteAtomic(_fs, "relativ.json", 1);
        _fs.File.Exists("relativ.json").ShouldBeTrue();
        JsonFile.Delete(_fs, "relativ.json");
        JsonFile.Delete(_fs, "relativ.json");
        _fs.File.Exists("relativ.json").ShouldBeFalse();

        Should.Throw<ArgumentNullException>(() => JsonFile.Read<int>(null!, "x"));
        Should.Throw<ArgumentNullException>(() => JsonFile.WriteAtomic(null!, "x", 1));
        Should.Throw<ArgumentNullException>(() => JsonFile.MoveAside(null!, "x", DateTimeOffset.Now));
        Should.Throw<ArgumentNullException>(() => JsonFile.Delete(null!, "x"));
    }

    [Fact]
    public void Library_adds_replaces_renames_moves_and_removes()
    {
        var library = new ProfileLibrary(Store);
        var changes = 0;
        library.Changed += (_, _) => changes++;

        library.Save(Named("Monitore"));
        library.Save(Named("TV"));
        library.Save(Named("tv") with { Audio = null });
        library.Profiles.Select(p => p.Name).ShouldBe(["Monitore", "tv"]);

        library.Rename("tv", " Fernseher ");
        library.Move("Fernseher", -5);
        library.Profiles.Select(p => p.Name).ShouldBe(["Fernseher", "Monitore"]);
        library.Move("Fernseher", 0);
        library.Move("gibt es nicht", 1);

        library.Remove("Monitore");
        library.Remove("gibt es nicht");
        library.Profiles.Select(p => p.Name).ShouldBe(["Fernseher"]);
        changes.ShouldBe(6);

        var reloaded = new ProfileLibrary(Store);
        reloaded.Load();
        reloaded.Profiles.Select(p => p.Name).ShouldBe(["Fernseher"]);
        reloaded.LoadWarning.ShouldBeNull();
    }

    [Fact]
    public void Library_protects_names()
    {
        var library = new ProfileLibrary(Store);
        library.Save(Named("Monitore"));
        library.Save(Named("TV"));

        Should.Throw<InvalidOperationException>(() => library.Rename("TV", "monitore")).Message.ShouldBe("Ein Profil \"monitore\" gibt es schon.");
        Should.Throw<InvalidOperationException>(() => library.Rename("Kino", "Neu")).Message.ShouldBe("Profil \"Kino\" gibt es nicht.");
        Should.Throw<ArgumentException>(() => library.Rename("TV", " "));
        Should.Throw<ArgumentNullException>(() => library.Save(null!));
        library.Rename("TV", "tv");
        library.Find("TV")!.Name.ShouldBe("tv");
        library.UniqueName("Monitore ").ShouldBe("Monitore 2");
        library.UniqueName("Kino").ShouldBe("Kino");
    }

    [Fact]
    public void Library_reports_load_warnings()
    {
        _fs.AddFile(Paths.ProfilesFile, new MockFileData("nicht json"));
        var library = new ProfileLibrary(Store);
        var changed = false;
        library.Changed += (_, _) => changed = true;

        library.Load();

        changed.ShouldBeTrue();

        library.LoadWarning.ShouldNotBeNull();
        library.Profiles.ShouldBeEmpty();
    }

    [Fact]
    public void Safety_store_keeps_pending_and_last_confirmed_state()
    {
        var safety = new SafetyStore(Paths, _fs);
        safety.LoadPending().ShouldBeNull();
        safety.LoadLastConfirmed().ShouldBeNull();

        var snapshot = new SafetySnapshot(new RawDisplayConfig("ccd-v1", [1, 2, 3]), Named("Vorher"), _time.GetUtcNow());
        safety.SavePending(snapshot);
        safety.SaveLastConfirmed(Named("Bestätigt"));

        var pending = safety.LoadPending()!;
        pending.Display!.Data.ShouldBe(new byte[] { 1, 2, 3 });
        pending.State.Name.ShouldBe("Vorher");
        safety.LoadLastConfirmed()!.Name.ShouldBe("Bestätigt");

        safety.ClearPending();
        safety.LoadPending().ShouldBeNull();
    }

    [Fact]
    public void Safety_store_treats_damaged_files_as_missing()
    {
        _fs.AddFile(Paths.PendingRevertFile, new MockFileData("{"));
        _fs.AddFile(Paths.LastConfirmedFile, new MockFileData("["));
        var safety = new SafetyStore(Paths, _fs);

        safety.LoadPending().ShouldBeNull();
        safety.LoadLastConfirmed().ShouldBeNull();
    }

    private sealed class ProfileLoadComparer : IEqualityComparer<ProfileLoadResult>
    {
        public bool Equals(ProfileLoadResult? x, ProfileLoadResult? y) => x!.Profiles.Count == y!.Profiles.Count && x.Warning == y.Warning;

        public int GetHashCode(ProfileLoadResult obj) => 0;
    }
}
