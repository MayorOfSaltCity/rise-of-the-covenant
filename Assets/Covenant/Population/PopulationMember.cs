using System.Linq;
using UnityEngine.Rendering;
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
    // Authored Id is a canon identifier and may be empty or shared by several bodies.
    // All runtime ownership, residency and economy lookups must use the bound stable identity.
    public string StableId=>Sheet!=null?Sheet.StableId:Id;
    public void BindSheet(PopulationCharacterSheet sheet) { if(Sheet!=null && Sheet.StableId!=sheet.StableId) throw new System.InvalidOperationException("Character identity cannot change"); Sheet=sheet; }
    public enum MeshState { MemoryOnly, Prepared, Visible }
    public MeshState Presentation { get; private set; }=MeshState.Visible;
    bool managed;
    int visualLod=-1;
    bool visibleMeshReady;
    public bool IsPresented=>gameObject.activeInHierarchy&&(!managed||Presentation==MeshState.Visible);
    public bool HasGeneratedMesh=>GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r=>r.sharedMesh!=null&&r.sharedMesh.vertexCount>0);
    public void InitializePresentation()
    {
        managed=true;Presentation=MeshState.MemoryOnly;visualLod=-1;
    }
    public void PreparePresentation()
    {
        if(!managed||Presentation!=MeshState.MemoryOnly)return;
        Presentation=MeshState.Prepared;visualLod=-1;
        SetRuntimePresentation(false);
        gameObject.SetActive(true);
        // The installed UMA version already manages avatar activation. Existing generated
        // meshes can be reused; do not call legacy cleanup/reload methods or destroy vendor assets.
        ApplyRenderState();
    }
    public void ShowPresentation(int lod)
    {
        if(!managed||Presentation==MeshState.MemoryOnly)return;
        if(Presentation==MeshState.Visible&&visualLod==lod)return;
        bool changed=Presentation!=MeshState.Visible;
        Presentation=MeshState.Visible;
        if(changed){SetRuntimePresentation(true);GetComponent<PopulationLife>()?.ResumePresentation();}
        if(changed||visualLod!=lod){visualLod=lod;visibleMeshReady=HasGeneratedMesh;ApplyRenderState();}
    }
    public void HidePresentation()
    {
        if(!managed||Presentation!=MeshState.Visible)return;
        Presentation=MeshState.Prepared;visualLod=-1;
        SetRuntimePresentation(false);GetComponent<PopulationLife>()?.PausePresentation();
        ApplyRenderState();
    }
    public void EvictPresentation()
    {
        if(!managed)return;
        Presentation=MeshState.MemoryOnly;visualLod=-1;
        SetRuntimePresentation(false);
        ApplyRenderState();
        gameObject.SetActive(false); // inactive cached UMA mesh performs no rendering or animation
        // This installed UMA release owns the generated mesh and atlas resources. Retain its
        // inactive cache until a supported resource-reclamation contract is available.
    }
    void SetRuntimePresentation(bool value)
    {
        var actions=GetComponent<Covenant.Characters.Actions.CharacterActions>();if(actions!=null)actions.enabled=value;
        var controller=GetComponent<CharacterController>();if(controller!=null)controller.enabled=value;
        var quest=GetComponent<Covenant.Quests.QuestMarker>();if(quest!=null)quest.enabled=value;
    }
    void ApplyRenderState()
    {
        if(!managed)return;
        bool visible=Presentation==MeshState.Visible;
        foreach(var r in GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=!visible;
        if(!visible){foreach(var animator in GetComponentsInChildren<Animator>(true))animator.cullingMode=AnimatorCullingMode.CullCompletely;return;}
        foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skin.quality=visualLod>0?SkinQuality.Bone2:SkinQuality.Auto;
            skin.shadowCastingMode=visualLod>0?ShadowCastingMode.Off:ShadowCastingMode.On;
            skin.updateWhenOffscreen=false;
        }
        foreach(var animator in GetComponentsInChildren<Animator>(true))
            animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
    }
    void LateUpdate()
    {
        // A newly generated UMA renderer can arrive asynchronously during preparation.
        if(managed&&Presentation==MeshState.Prepared)ApplyRenderState();
        else if(managed&&Presentation==MeshState.Visible&&!visibleMeshReady)
        {
            // UMA may assemble its renderer after normal activation; do not require a mesh
            // before allowing activation. Apply the presentation settings when it arrives.
            visibleMeshReady=HasGeneratedMesh;ApplyRenderState();
        }
    }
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
        ApplyRenderState();
    }
}
