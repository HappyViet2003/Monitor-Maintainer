using System.IO.Abstractions;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>
/// The state before a change: the exact display configuration (valid until reboot)
/// plus a reboot-proof description of everything as a profile.
/// </summary>
public sealed record SafetySnapshot(RawDisplayConfig? Display, Profile State, DateTimeOffset CreatedAt);

/// <summary>
/// Persists the state needed to undo a change: <c>pending-revert.json</c> is written before every change and
/// deleted once the user keeps it, so a crash during the countdown is undone at the next start.
/// <c>last-confirmed.json</c> is the target of the emergency hotkey.
/// </summary>
public sealed class SafetyStore(AppPaths paths, IFileSystem fileSystem)
{
    public void SavePending(SafetySnapshot snapshot) => JsonFile.WriteAtomic(fileSystem, paths.PendingRevertFile, snapshot);

    public SafetySnapshot? LoadPending() => ReadOrNull<SafetySnapshot>(paths.PendingRevertFile);

    public void ClearPending() => JsonFile.Delete(fileSystem, paths.PendingRevertFile);

    public void SaveLastConfirmed(Profile state) => JsonFile.WriteAtomic(fileSystem, paths.LastConfirmedFile, state);

    public Profile? LoadLastConfirmed() => ReadOrNull<Profile>(paths.LastConfirmedFile);

    private T? ReadOrNull<T>(string path)
        where T : class
    {
        try
        {
            return JsonFile.Read<T>(fileSystem, path);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
