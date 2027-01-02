using System.Collections.Generic;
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
    readonly List<Renderer> renderers=new List<Renderer>();
    readonly List<SkinnedMeshRenderer> skins=new List<SkinnedMeshRenderer>();
    readonly List<Animator> animators=new List<Animator>();
    Animator humanoid;
    int cachedRevision=-1;
    float nextVisualScan;
    bool visualDirty=true;
    public int VisualLod=>visualLod;
    public Animator HumanoidAnimator { get { CacheVisuals();return humanoid; } }
    public Animator AnyAnimator { get { CacheVisuals();return animators.Count>0?animators[0]:null; } }
    void OnTransformChildrenChanged(){visualDirty=true;}
    void CacheVisuals()
    {
        if(!visualDirty&&cachedRevision==AvatarRevision&&Time.unscaledTime<nextVisualScan)return;
        // UMA can finish below a grandchild after RecipeUpdated. Retry at a bounded rate while
        // waiting, and invalidate immediately on recipe or direct hierarchy changes.
        GetComponentsInChildren<Renderer>(true,renderers);
        skins.Clear();
        foreach(var renderer in renderers)if(renderer is SkinnedMeshRenderer skin)skins.Add(skin);
        GetComponentsInChildren<Animator>(true,animators);
        humanoid=null;
        foreach(var animator in animators)if(animator!=null&&animator.avatar!=null&&animator.avatar.isValid&&animator.avatar.isHuman){humanoid=animator;break;}
        cachedRevision=AvatarRevision;visualDirty=false;nextVisualScan=Time.unscaledTime+.5f;
    }
    public bool IsPresented=>gameObject.activeInHierarchy&&(!managed||Presentation==MeshState.Visible);
    public bool HasGeneratedMesh { get { CacheVisuals();foreach(var skin in skins)if(skin!=null&&skin.sharedMesh!=null&&skin.sharedMesh.vertexCount>0)return true;return false; } }
    public void InitializePresentation()
    {
        managed=true;Presentation=MeshState.MemoryOnly;visualLod=-1;SyncFootprints();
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
        SyncFootprints();
        if(!managed)return;
        CacheVisuals();
        bool visible=Presentation==MeshState.Visible;
        foreach(var r in renderers)if(r!=null)r.forceRenderingOff=!visible;
        if(!visible){foreach(var animator in animators)if(animator!=null)animator.cullingMode=AnimatorCullingMode.CullCompletely;return;}
        foreach(var skin in skins)
        {
            if(skin==null)continue;
            skin.quality=visualLod>0?SkinQuality.Bone2:SkinQuality.Auto;
            skin.shadowCastingMode=visualLod>0?ShadowCastingMode.Off:ShadowCastingMode.On;
            skin.updateWhenOffscreen=false;
        }
        foreach(var animator in animators)
            if(animator!=null){animator.enabled=true;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;}
    }
    void LateUpdate()
    {
        // A newly generated UMA renderer can arrive asynchronously during preparation.
        if(managed&&Presentation==MeshState.Prepared&&(visualDirty||Time.unscaledTime>=nextVisualScan))
        {visualDirty=true;ApplyRenderState();}
        else if(managed&&Presentation==MeshState.Visible&&(!visibleMeshReady||visualDirty)&&(visualDirty||Time.unscaledTime>=nextVisualScan))
        {
            // UMA may assemble its renderer after normal activation; do not require a mesh
            // before allowing activation. Apply the presentation settings when it arrives.
            visibleMeshReady=HasGeneratedMesh;ApplyRenderState();
        }
    }
    bool hooked;

    Covenant.Runtime.TerrainFootprintActor footprintActor;
    void SyncFootprints()
    {
        if (footprintActor == null) footprintActor = GetComponent<Covenant.Runtime.TerrainFootprintActor>();
        if (footprintActor == null) footprintActor = gameObject.AddComponent<Covenant.Runtime.TerrainFootprintActor>();
        footprintActor.enabled = isActiveAndEnabled && IsPresented;
    }
    void OnEnable() => SyncFootprints();
    void OnDisable() { if (footprintActor != null) footprintActor.enabled = false; }
    void Awake() { Hook(); SyncFootprints(); }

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
        visibleMeshReady=false;visualDirty=true;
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
