namespace EchoData.Dialogue;

/// <summary>The local character's name and its parts, as replaced by <see cref="DialogueText.Normalize"/>.</summary>
/// <param name="Full">The full name as given.</param>
/// <param name="First">The first name (the whole trimmed name when it has no space).</param>
/// <param name="Last">The last name, empty when the name has no space.</param>
public readonly record struct PlayerName(string Full, string First, string Last)
{
    /// <summary>Splits a full character name at its first space.</summary>
    /// <param name="full">The full character name, e.g. "Alisa Rhyne".</param>
    /// <returns>The name with <see cref="Full"/> set to <paramref name="full"/> unchanged.</returns>
    public static PlayerName FromFull(string full)
    {
        var trimmed = full.Trim();
        var space = trimmed.IndexOf(' ');
        if (space < 0)
            return new PlayerName(full, trimmed, "");
        return new PlayerName(full, trimmed[..space], trimmed[(space + 1)..].Trim());
    }
}
