namespace MonitorMaintainer.Core.Profiles;

/// <summary>The user's profiles in their order; every change is saved immediately.</summary>
public sealed class ProfileLibrary(ProfileStore store)
{
    private List<Profile> _profiles = [];

    public event EventHandler? Changed;

    public IReadOnlyList<Profile> Profiles => _profiles;

    /// <summary>Explains a problem found while loading (e.g. a damaged file that was moved aside).</summary>
    public string? LoadWarning { get; private set; }

    public void Load()
    {
        var result = store.Load();
        _profiles = [.. result.Profiles];
        LoadWarning = result.Warning;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Profile? Find(string name) =>
        _profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));

    /// <summary>Adds a profile or replaces the one with the same name (keeping its position).</summary>
    public void Save(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var index = _profiles.FindIndex(p => string.Equals(p.Name, profile.Name, StringComparison.CurrentCultureIgnoreCase));
        if (index >= 0)
        {
            _profiles[index] = profile;
        }
        else
        {
            _profiles.Add(profile);
        }

        Persist();
    }

    /// <exception cref="InvalidOperationException">Another profile already has the new name.</exception>
    public void Rename(string oldName, string newName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        newName = newName.Trim();
        var profile = Find(oldName) ?? throw new InvalidOperationException($"Profil \"{oldName}\" gibt es nicht.");
        if (Find(newName) is { } other && !ReferenceEquals(other, profile))
        {
            throw new InvalidOperationException($"Ein Profil \"{newName}\" gibt es schon.");
        }

        _profiles[_profiles.IndexOf(profile)] = profile with { Name = newName };
        Persist();
    }

    public void Remove(string name)
    {
        if (Find(name) is { } profile)
        {
            _profiles.Remove(profile);
            Persist();
        }
    }

    public void Move(string name, int offset)
    {
        if (Find(name) is not { } profile)
        {
            return;
        }

        var index = _profiles.IndexOf(profile);
        var target = Math.Clamp(index + offset, 0, _profiles.Count - 1);
        if (target == index)
        {
            return;
        }

        _profiles.RemoveAt(index);
        _profiles.Insert(target, profile);
        Persist();
    }

    /// <summary>"Monitore", "Monitore 2", … – the first name not taken yet.</summary>
    public string UniqueName(string baseName)
    {
        var name = baseName.Trim();
        for (var i = 2; Find(name) is not null; i++)
        {
            name = $"{baseName.Trim()} {i}";
        }

        return name;
    }

    private void Persist()
    {
        store.Save(_profiles);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
