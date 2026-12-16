using Lumina.Data;

namespace EchoData.Dialogue;

/// <summary>Finds every dialogue line an NPC can speak, keyed language-independently.</summary>
public interface INpcDialogueLookup
{
    /// <summary>
    /// Resolves the ENpcData values of an ENpcBase row to raw sheet lines. Never throws for missing or
    /// unusable game data; such cases are reported in <see cref="NpcDialogue"/>.
    /// </summary>
    /// <param name="enpcBaseId">Row id in ENpcBase (the targeted NPC's base id).</param>
    /// <param name="language">Language of the returned texts; the row keys do not depend on it.</param>
    NpcDialogue GetLines(uint enpcBaseId, Language language);
}
