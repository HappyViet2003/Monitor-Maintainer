using System.IO.Abstractions;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>Result of loading the profiles; <see cref="Warning"/> explains a recovered problem.</summary>
public sealed record ProfileLoadResult(IReadOnlyList<Profile> Profiles, string? Warning);

/// <summary>Stores the profiles in <c>profiles.json</c>.</summary>
public sealed class ProfileStore(AppPaths paths, IFileSystem fileSystem, TimeProvider? time = null)
{
    public const int CurrentSchemaVersion = 1;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public ProfileLoadResult Load()
    {
        ProfileDocument? document;
        try
        {
            document = JsonFile.Read<ProfileDocument>(fileSystem, paths.ProfilesFile);
        }
        catch (InvalidDataException)
        {
            var backup = JsonFile.MoveAside(fileSystem, paths.ProfilesFile, _time.GetLocalNow());
            return new ProfileLoadResult([], $"Die Profil-Datei war beschädigt und wurde nach {Path.GetFileName(backup)} verschoben.");
        }

        if (document is null)
        {
            return new ProfileLoadResult([], null);
        }

        if (document.SchemaVersion > CurrentSchemaVersion)
        {
            return new ProfileLoadResult([], "Die Profil-Datei stammt von einer neueren Version der App und wird nicht verändert.");
        }

        var valid = (document.Profiles ?? []).Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToList();
        return new ProfileLoadResult(valid, null);
    }

    public void Save(IReadOnlyList<Profile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        JsonFile.WriteAtomic(fileSystem, paths.ProfilesFile, new ProfileDocument(CurrentSchemaVersion, profiles));
    }

    private sealed record ProfileDocument(int SchemaVersion, IReadOnlyList<Profile>? Profiles);
}
