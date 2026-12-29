using System;
using UnityEngine;
using System.IO;
using Object=UnityEngine.Object;

namespace FlyLab
{
    // Dedicated camera renders of the calibrated sugar trial. The UI, plate
    // and decorative layer never reach these targets. Use ./demo --capas.
    internal static class PrintLayers
    {
        internal static void Save(Lab lab)
        {
            string dir=Environment.GetEnvironmentVariable("FLY_LAYERS");
            if(string.IsNullOrWhiteSpace(dir))throw new ArgumentException("Falta FLY_LAYERS");
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(dir,"Fondo negro"));
            var stage=lab.stage;
            var map=lab.view;
            var fly=stage.lens;
            var lens=fly.GetComponent<MacroLens>();
            var instrument=stage.plate.transform.parent.gameObject;
            var material=new Material(Resources.Load<Shader>("Shaders/Matte"));
            bool active=instrument.activeSelf,tube=stage.pipette.gameObject.activeSelf;
            var prior=RenderTexture.active;
            int time=lab.brain.Tick,count=lab.brain.Total;
            void Export(Camera camera,string name,bool atlas,bool capillary)
            {
                int width=4096,height=atlas?2304:2816;
                int aa=atlas?1:4;
                var black=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,aa);
                var white=atlas?null:RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,aa);
                var result=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
                var target=camera.targetTexture;
                var clear=camera.backgroundColor;
                bool wasEnabled=camera.enabled;
                float ratio=camera.aspect,scale=map.PixelScale;
                try
                {
                    camera.enabled=false;
                    camera.targetTexture=black;
                    float aspect=(float)width/height;
                    if(atlas)
                    {
                        map.Presenting=true;
                        map.PixelScale=width/650f;
                        camera.aspect=aspect;map.Home();
                    }
                    else
                    {
                        stage.pipette.gameObject.SetActive(capillary);
                        stage.Frame(aspect);lab.ui.cranial.Draw(true);
                    }
                    camera.backgroundColor=atlas?Color.clear:Color.black;
                    camera.Render();
                    if(!atlas)
                    {
                        camera.targetTexture=white;camera.backgroundColor=Color.white;
                        camera.Render();
                    }
                    material.SetTexture("_White",white);
                    material.SetFloat("_Atlas",atlas?1:0);
                    material.SetFloat("_Glass",capillary?1:0);
                    for(int pass=0;pass<2;pass++)
                    {
                        material.SetFloat("_Black",pass);
                        Graphics.Blit(black,result,material);
                        RenderTexture.active=result;
                        var image=new Texture2D(width,height,pass==0?TextureFormat.RGBA32:TextureFormat.RGB24,false);
                        try
                        {
                            image.ReadPixels(new Rect(0,0,width,height),0,0,false);
                            image.Apply(false);
                            string path=Path.Combine(pass==0?dir:Path.Combine(dir,"Fondo negro"),name+".png");
                            File.WriteAllBytes(path,image.EncodeToPNG());
                            Debug.Log($"Capa guardada {width}x{height} {path}");
                        }
                        finally{Object.DestroyImmediate(image);}
                    }
                }
                finally
                {
                    RenderTexture.active=prior;
                    camera.backgroundColor=clear;camera.targetTexture=target;
                    camera.aspect=ratio;camera.enabled=wasEnabled;
                    if(atlas){map.Presenting=false;map.PixelScale=scale;map.Home();}
                    material.SetTexture("_White",null);
                    RenderTexture.ReleaseTemporary(result);
                    RenderTexture.ReleaseTemporary(black);
                    if(white)RenderTexture.ReleaseTemporary(white);
                }
            }
            try
            {
                instrument.SetActive(false);lens.Still=true;
                Shader.SetGlobalFloat("_FerMatte",1);
                Export(fly,"Mosca-con-sacarosa",false,true);
                Export(map.Lens,"Cerebro",true,false);
                Export(fly,"Mosca",false,false);
                if(lab.brain.Tick!=time || lab.brain.Total!=count)throw new InvalidOperationException("El reloj cambió durante la exposición.");
                Debug.Log($"Layers ready. {time} ticks, {count} spikes.");
            }
            finally
            {
                instrument.SetActive(active);stage.pipette.gameObject.SetActive(tube);
                lens.Still=false;Shader.SetGlobalFloat("_FerMatte",0);Object.Destroy(material);
            }
        }
    }
}
