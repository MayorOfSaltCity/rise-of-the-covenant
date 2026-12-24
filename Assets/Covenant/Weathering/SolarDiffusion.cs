using UnityEngine;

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
        public bool HasRegionalField => field!=null && field.Texture!=null;

        void OnEnable()
        {
            view=GetComponent<Camera>();
            var shader=Resources.Load<Shader>("Covenant/SolarDiffusion");
            if(!SystemInfo.supports3DTextures||!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf)||shader==null||!shader.isSupported)return;
            previousDepth=view.depthTextureMode;view.depthTextureMode|=DepthTextureMode.Depth;
            material=new Material(shader);
            field=new RegionalAtmosphereField();
            next=0;
        }
        // Composite the atmosphere into opaque world geometry, then render actual particles
        // and luminous transparent materials normally, rather than tinting their colours again.
        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            if(!HasRegionalField||material==null||view.orthographic)
            {Graphics.Blit(source,destination);return;}
            if(Time.unscaledTime>=next)
            {
                field.Rebuild(view.transform.position);
                next=Time.unscaledTime+.33f;
            }
            material.SetTexture("_RegionField",field.Texture);
            material.SetVector("_RegionOrigin",field.Origin);
            material.SetVector("_RegionSize",RegionalAtmosphereField.Size);
            material.SetVector("_CameraWorld",view.transform.position);
            material.SetMatrix("_CameraToWorld",view.cameraToWorldMatrix);
            material.SetMatrix("_InverseProjection",GL.GetGPUProjectionMatrix(view.projectionMatrix,true).inverse);
            material.SetFloat("_MaxSteps",QualitySettings.GetQualityLevel()==0?12:24);
            int divisor=QualitySettings.GetQualityLevel()==0?3:2;
            var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)?RenderTextureFormat.ARGBHalf:RenderTextureFormat.ARGB32;
            var medium=RenderTexture.GetTemporary(Mathf.Max(1,source.width/divisor),Mathf.Max(1,source.height/divisor),0,format,RenderTextureReadWrite.Linear);
            try
            {
                medium.filterMode=FilterMode.Bilinear;medium.wrapMode=TextureWrapMode.Clamp;
                Graphics.Blit(source,medium,material,0);
                material.SetTexture("_MediumTex",medium);
                material.SetVector("_MediumTexel",new Vector4(1f/medium.width,1f/medium.height,medium.width,medium.height));
                Graphics.Blit(source,destination,material,1);
            }
            finally{RenderTexture.ReleaseTemporary(medium);}
        }
        void OnDisable()
        {
            if(material!=null)
            {
                if(view!=null)view.depthTextureMode=previousDepth;
                Destroy(material);
            }
            material=null;
            field?.Dispose();field=null;
        }
    }
}
