using UnityEngine;
namespace Covenant.Weathering
{
    [RequireComponent(typeof(Camera))]
    public sealed class SolarDiffusion : MonoBehaviour
    {
        public Light Sun;
        public float Daylight, Density;
        Material material;
        Camera view;
        void OnEnable()
        {
            view=GetComponent<Camera>();
            view.depthTextureMode |= DepthTextureMode.Depth;
            var shader=Resources.Load<Shader>("Covenant/SolarDiffusion");
            if(shader!=null && shader.isSupported) material=new Material(shader);
        }
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if(material==null || Sun==null || QualitySettings.GetQualityLevel()==0)
            { Graphics.Blit(source,destination); return; }
            var direction=view.worldToCameraMatrix.MultiplyVector(-Sun.transform.forward);
            material.SetVector("_SolarDirection",new Vector4(direction.x,direction.y,direction.z,0));
            material.SetVector("_Atmosphere",new Vector4(Daylight,Density,0,0));
            material.SetMatrix("_InverseProjection",GL.GetGPUProjectionMatrix(view.projectionMatrix,true).inverse);
            Graphics.Blit(source,destination,material);
        }
        void OnDisable(){if(material!=null)Destroy(material);material=null;}
    }
}
