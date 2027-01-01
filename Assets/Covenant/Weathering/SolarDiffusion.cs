using UnityEngine;
using Covenant.Performance;

namespace Covenant.Weathering
{
    /// <summary>Regional participating media, not a screen-distance colour grade.
    /// The camera is only the observer; density and incident light live in world space.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SolarDiffusion : MonoBehaviour
    {
        Material material;
        Camera view;
        RegionalAtmosphereField field;
        DepthTextureMode previousDepth;
        float next;
        int transportPass=-1,compositePass=-1;
        bool depthChanged;
        RenderTexture medium;
        Matrix4x4 lastView,lastProjection;
        float nextTransport;
        PerformanceTier lastTier=(PerformanceTier)(-1);
        public bool HasRegionalField => field!=null && field.Texture!=null;

        void OnEnable()
        {
            view=GetComponent<Camera>();
            var shader=Resources.Load<Shader>("Covenant/SolarDiffusion");
            if(!SystemInfo.supports3DTextures||!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf)||shader==null||!shader.isSupported)return;
            material=new Material(shader);
            transportPass=material.FindPass("REGIONAL_TRANSPORT");compositePass=material.FindPass("REGIONAL_COMPOSITE");
            if(transportPass<0||compositePass<0){RejectMaterial("Missing atmospheric passes.");return;}
#if UNITY_EDITOR
            // Compile both real passes synchronously before allowing any camera post-processing.
            UnityEditor.ShaderUtil.CompilePass(material,transportPass,true);
            UnityEditor.ShaderUtil.CompilePass(material,compositePass,true);
            if(UnityEditor.ShaderUtil.ShaderHasError(shader)||!UnityEditor.ShaderUtil.IsPassCompiled(material,transportPass)||!UnityEditor.ShaderUtil.IsPassCompiled(material,compositePass))
            {RejectMaterial("Regional atmosphere shader did not compile; see Unity shader diagnostics.");return;}
#endif
            previousDepth=view.depthTextureMode;view.depthTextureMode|=DepthTextureMode.Depth;depthChanged=true;
            field=new RegionalAtmosphereField();
            next=0;
            nextTransport=0;
        }
        void RejectMaterial(string reason)
        {
            Debug.LogWarning(reason,this);
            ReleaseMedium();
            if(material!=null)Destroy(material);material=null;
            field?.Dispose();field=null;
            if(depthChanged&&view!=null)view.depthTextureMode=previousDepth;
            depthChanged=false;
        }
        // Composite the atmosphere into opaque world geometry, then render actual particles
        // and luminous transparent materials normally, rather than tinting their colours again.
        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            if(!HasRegionalField||material==null||view.orthographic||!material.shader.isSupported||transportPass<0||compositePass<0)
            {Graphics.Blit(source,destination);return;}
            var tier=MobilePerformance.RenderTier;
            bool rebuilt=Time.unscaledTime>=next;
            if(rebuilt)
            {
                field.Rebuild(view.transform.position);
                next=Time.unscaledTime+(tier==PerformanceTier.Low?1f:tier==PerformanceTier.Balanced?.66f:.5f);
            }
            int divisor=tier==PerformanceTier.Low?4:tier==PerformanceTier.Balanced?3:2;
            var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)?RenderTextureFormat.ARGBHalf:RenderTextureFormat.ARGB32;
            int width=Mathf.Max(1,source.width/divisor),height=Mathf.Max(1,source.height/divisor);
            bool resized=medium==null||medium.width!=width||medium.height!=height||medium.format!=format;
            if(resized)
            {
                ReleaseMedium();
                medium=new RenderTexture(width,height,0,format,RenderTextureReadWrite.Linear){name="Cached regional transport"};
                medium.filterMode=FilterMode.Bilinear;medium.wrapMode=TextureWrapMode.Clamp;
                medium.Create();
            }
            // A cached view is only reused while its projection and pose match. Turning or moving
            // immediately refreshes transport rather than dragging stale fog across silhouettes.
            var currentView=view.worldToCameraMatrix;var currentProjection=view.projectionMatrix;
            bool changed=lastView!=currentView||lastProjection!=currentProjection;
            if(resized||rebuilt||changed||lastTier!=tier||Time.unscaledTime>=nextTransport)
            {
                material.SetTexture("_RegionField",field.Texture);
                material.SetVector("_RegionOrigin",field.Origin);
                material.SetVector("_RegionSize",RegionalAtmosphereField.Size);
                material.SetVector("_CameraWorld",view.transform.position);
                material.SetMatrix("_CovenantCameraToWorld",view.cameraToWorldMatrix);
                material.SetMatrix("_InverseProjection",GL.GetGPUProjectionMatrix(currentProjection,true).inverse);
                material.SetFloat("_MaxSteps",tier==PerformanceTier.Low?8:tier==PerformanceTier.Balanced?12:16);
                if(!material.SetPass(transportPass)){RejectMaterial("Regional transport pass unavailable; bypassing atmosphere.");Graphics.Blit(source,destination);return;}
                Graphics.Blit(source,medium,material,transportPass);
                lastView=currentView;lastProjection=currentProjection;lastTier=tier;
                nextTransport=Time.unscaledTime+(tier==PerformanceTier.Low?.1f:tier==PerformanceTier.Balanced?1f/15f:.05f);
            }
            material.SetTexture("_MediumTex",medium);
            material.SetVector("_MediumTexel",new Vector4(1f/medium.width,1f/medium.height,medium.width,medium.height));
            if(!material.SetPass(compositePass)){RejectMaterial("Regional composite pass unavailable; bypassing atmosphere.");Graphics.Blit(source,destination);return;}
            Graphics.Blit(source,destination,material,compositePass);
        }
        void ReleaseMedium(){if(medium!=null){medium.Release();Destroy(medium);medium=null;}}
        void OnDisable()
        {
            ReleaseMedium();
            if(depthChanged&&view!=null)view.depthTextureMode=previousDepth;
            depthChanged=false;
            if(material!=null)Destroy(material);
            material=null;
            field?.Dispose();field=null;
        }
    }
}
