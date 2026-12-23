using System;
using System.Collections.Generic;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace Covenant.Wardrobe
{
    [CreateAssetMenu(menuName = "Covenant/Garment Index")]
    public sealed class GarmentIndex : ScriptableObject
    {
        [Serializable]
        public sealed class Garment
        {
            public string Id;
            public string Name;
            public string AssetPath;
            public string EquipmentSlot;
            public string[] CompatibleRaces;
            public UMAWardrobeRecipe Recipe;
        }

        public Garment[] Garments = Array.Empty<Garment>();
        public static GarmentIndex Load() => Resources.Load<GarmentIndex>("Covenant/GarmentIndex");

        public Garment Get(string id)
        {
            foreach (var garment in Garments)
                if (garment != null && garment.Id == id) return garment;
            throw new KeyNotFoundException("Unknown garment: " + id);
        }

        public void ApplyPreload(DynamicCharacterAvatar avatar, IEnumerable<string> ids)
        {
            if (avatar == null) throw new ArgumentNullException(nameof(avatar));
            var resolved = new List<UMAWardrobeRecipe>();
            foreach (var id in ids)
            {
                var garment = Get(id);
                if (garment.Recipe == null)
                    throw new InvalidOperationException("Missing garment asset: " + id);
                resolved.Add(garment.Recipe);
            }
            foreach (var recipe in resolved)
                avatar.preloadWardrobeRecipes.recipes.Add(
                    new DynamicCharacterAvatar.WardrobeRecipeListItem(recipe));
        }
    }
}
