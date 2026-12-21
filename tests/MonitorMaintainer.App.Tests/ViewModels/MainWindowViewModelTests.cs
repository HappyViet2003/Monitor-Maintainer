using System.IO;
using System.IO.Abstractions.TestingHelpers;
using MonitorMaintainer.App.Services;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;
using NSubstitute;

namespace MonitorMaintainer.App.Tests.ViewModels;

public class MainWindowViewModelTests
{
    private static readonly AppPaths Paths = new(Path.Combine(Path.GetTempPath(), "mm-vm"));

    private readonly ProfileLibrary _library = new(new ProfileStore(Paths, new MockFileSystem()));
    private readonly IProfileActions _actions = Substitute.For<IProfileActions>();
    private readonly IAppDialogs _dialogs = Substitute.For<IAppDialogs>();

    public MainWindowViewModelTests() => _actions.Settings.Returns(new AppSettings());

    [Fact]
    public void Exposes_title_data_directory_and_empty_state()
    {
        var vm = new MainWindowViewModel(Paths, _library, _actions, _dialogs);

        vm.Title.ShouldBe("Monitor Maintainer");
        vm.DataDirectory.ShouldBe(Paths.Root);
        vm.HasProfiles.ShouldBeFalse();
        vm.Status.ShouldBe("Noch keine Profile.");
        vm.HasUpdates.ShouldBeFalse();
        vm.Update.ShouldBeNull();
    }

    [Fact]
    public void Carries_the_update_view_model()
    {
        var update = new UpdateViewModel(Substitute.For<IUpdateActions>());

        var vm = new MainWindowViewModel(Paths, _library, _actions, _dialogs, update);

        vm.Update.ShouldBeSameAs(update);
        vm.HasUpdates.ShouldBeTrue();
    }

    [Fact]
    public void Shows_version_and_copyright_holder()
    {
        var vm = new MainWindowViewModel(Paths, _library, _actions, _dialogs);

        vm.About.ShouldStartWith("Version ");
        vm.About.ShouldEndWith(" · © 2026 HappyViet2003 · MIT-Lizenz");
    }

    [Fact]
    public void About_without_copyright_shows_only_the_version()
    {
        var bare = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
            new System.Reflection.AssemblyName("Bare") { Version = new Version(1, 2, 3, 4) },
            System.Reflection.Emit.AssemblyBuilderAccess.Run);

        MainWindowViewModel.DescribeAbout(bare).ShouldBe("Version 1.2.3");
        Should.Throw<ArgumentNullException>(() => MainWindowViewModel.DescribeAbout(null!));
    }

    [Fact]
    public void Lists_profiles_and_marks_the_active_one()
    {
        var tv = new Profile { Name = "TV" };
        _library.Save(new Profile { Name = "Monitore" });
        _library.Save(tv);
        _actions.FindActive().Returns(tv);

        var vm = new MainWindowViewModel(Paths, _library, _actions, _dialogs);

        vm.Profiles.Select(p => p.Name).ShouldBe(["Monitore", "TV"]);
        vm.Profiles[1].IsActive.ShouldBeTrue();
        vm.Status.ShouldBe("2 Profil(e), aktiv: TV");
    }

    [Fact]
    public void Requires_dependencies()
    {
        Should.Throw<ArgumentNullException>(() => new MainWindowViewModel(null!, _library, _actions, _dialogs));
        Should.Throw<ArgumentNullException>(() => new MainWindowViewModel(Paths, null!, _actions, _dialogs));
        Should.Throw<ArgumentNullException>(() => new MainWindowViewModel(Paths, _library, null!, _dialogs));
        Should.Throw<ArgumentNullException>(() => new MainWindowViewModel(Paths, _library, _actions, null!));
    }
}
