using System.IO;
using System.ComponentModel;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.App.Tests.ViewModels;

public class MainWindowViewModelTests
{
    private static readonly AppPaths Paths = new(Path.Combine(Path.GetTempPath(), "mm-vm"));

    [Fact]
    public void Exposes_title_and_data_directory()
    {
        var vm = new MainWindowViewModel(Paths);

        vm.Title.ShouldBe("Monitor Maintainer");
        vm.DataDirectory.ShouldBe(Paths.Root);
        vm.Status.ShouldBe("In Entwicklung");
    }

    [Fact]
    public void Status_change_raises_property_changed()
    {
        var vm = new MainWindowViewModel(Paths);
        var raised = new List<string?>();
        ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.Status = "Bereit";

        vm.Status.ShouldBe("Bereit");
        raised.ShouldContain(nameof(MainWindowViewModel.Status));
    }

    [Fact]
    public void Requires_paths()
    {
        Should.Throw<ArgumentNullException>(() => new MainWindowViewModel(null!));
    }
}
