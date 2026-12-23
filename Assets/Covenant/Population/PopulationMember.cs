using UMA;
using UMA.CharacterSystem;
using UnityEngine;

/// <summary>One inhabitant: identity plus the palette applied to its garments whenever UMA rebuilds it.</summary>
[RequireComponent(typeof(DynamicCharacterAvatar))]
public sealed class PopulationMember : MonoBehaviour
{
    public string Id;
    public string DisplayName;
    public Color Primary = Color.white;
    public Color Secondary = Color.white;
    // Authored at population generation; older scenes receive a role/landmark fallback at runtime.
    [System.Obsolete("Legacy wardrobe role, not employment")] public string Role;
    public string OutfitKey, SettlementPath, Landmark;
    public int AvatarRevision { get; private set; }
    public PopulationCharacterSheet Sheet { get; private set; }
    public void BindSheet(PopulationCharacterSheet sheet) { if(Sheet!=null && Sheet.StableId!=sheet.StableId) throw new System.InvalidOperationException("Character identity cannot change"); Sheet=sheet; }
    bool hooked;

    void Awake() => Hook();

    public void Hook()
    {
        if (hooked) return;
        var avatar = GetComponent<DynamicCharacterAvatar>();
        if (avatar.RecipeUpdated == null) avatar.RecipeUpdated = new UMADataEvent();
        avatar.RecipeUpdated.AddListener(Tint);
        hooked = true;
    }

    void Tint(UMAData data)
    {
        AvatarRevision++;
        foreach (var slot in data.umaRecipe.slotDataList)
        {
            var overlays = slot?.GetOverlayList();
            if (overlays == null || overlays.Count == 0) continue;
            var overlay = overlays[0];
            var name = overlay?.asset != null ? overlay.asset.overlayName : "";
            if (!name.Contains("_Overlay")) continue;
            bool upper = name.StartsWith("Shirt") || name.StartsWith("shirt") || name.StartsWith("Robe") || name.StartsWith("Dress");
            bool lower = name.StartsWith("Trouser") || name.StartsWith("Knicker") || name.StartsWith("Miner");
            if (!upper && !lower) continue;
            overlay.colorData = overlay.colorData.Duplicate();
            overlay.colorData.color = upper ? Primary : Secondary;
        }
    }
}
