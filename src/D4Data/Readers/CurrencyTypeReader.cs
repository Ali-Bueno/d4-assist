using D4Data.Casc;
using D4Data.Schema;

namespace D4Data.Readers;

/// <summary>
/// The eCurrencyType of a currency item (ItemDefinition.eCurrencyType, research/client-memory.md §4 currencies): the index of
/// its amount in the player's currency array. Read from the installed game files, so a patch that renumbers the types needs
/// no new constant.
/// </summary>
public sealed class CurrencyTypeReader(SnoStore store, TypeSchema schema)
{
    private const string ItemDefinition = "ItemDefinition", Field = "eCurrencyType";

    /// <summary>Null when the item or the field is unknown.</summary>
    public int? TypeOf(string itemName)
    {
        try
        {
            int group = schema.SnoGroup(ItemDefinition);
            int sno = store.Resolve(group, itemName);
            var blob = schema.IsInPayload(ItemDefinition, Field) ? store.Payload(group, sno) : store.Meta(group, sno);
            return blob?.I32(schema.Offset(ItemDefinition, Field));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null; // a schema or game files without the item or the field: the caller's fallback
        }
    }
}
