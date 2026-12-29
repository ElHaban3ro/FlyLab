using UnityEngine;

namespace FlyLab
{
    public class MacroLens : MonoBehaviour
    {
        public float focus=8.9f;
        internal float Aperture=1;
        internal bool Still;
        Material optics;
        void OnEnable()=>optics=new Material(Resources.Load<Shader>("Shaders/Lens"));
        void OnPreRender()=>Shader.SetGlobalFloat("_FlyFocus",focus);
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if(Aperture<=0)
            {
                Graphics.Blit(source,destination,optics,3);
                return;
            }
            int w=Mathf.Max(1,source.width/2),h=Mathf.Max(1,source.height/2);
            var reduced=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGBHalf);
            var bokeh=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGBHalf);
            try
            {
                reduced.filterMode=bokeh.filterMode=FilterMode.Bilinear;
                float radius=Mathf.Clamp(source.height*.0155f,4,Still?32:20)*Aperture;
                optics.SetFloat("_Radius",radius*.5f);
                Graphics.Blit(source,reduced,optics,0);
                Graphics.Blit(reduced,bokeh,optics,1);
                optics.SetTexture("_Bokeh",bokeh);
                Graphics.Blit(source,destination,optics,2);
            }
            finally
            {
                optics.SetTexture("_Bokeh",null);
                RenderTexture.ReleaseTemporary(reduced);
                RenderTexture.ReleaseTemporary(bokeh);
            }
        }
        void OnDisable(){if(optics)Destroy(optics);}
    }
}
