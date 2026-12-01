using System;
using Unity.Netcode;
using UnityEngine;

namespace ScaryParty.Lighting
{
    // Visual-only consumer. The gameplay assembly supplies the authoritative replicated night.
    public sealed class ProceduralSkyRuntime : IDisposable
    {
        public static Func<int> ReadNight;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ReadNight=null; }

        private Material material, original;
        private readonly Camera camera;
        private readonly bool cameraOnly;
        private Skybox cameraSkybox;
        private bool addedCameraSkybox, cameraCaptured, originalSkyboxEnabled;
        private CameraClearFlags originalClearFlags;
        public ProceduralSkyRuntime() {}
        public ProceduralSkyRuntime(Camera targetCamera)
        {
            if (targetCamera == null) throw new ArgumentNullException(nameof(targetCamera));
            camera = targetCamera;
            cameraOnly = true;
        }
        private ProceduralSkyProfile fallback;
        private ProceduralSkyPalette from, target;
        private ProceduralSkyProfile lastProfile;
        private int lastNight=int.MinValue;
        private float elapsed;
        public Material Material => material;
        public ProceduralSkyProfile ResolveProfile(ProceduralSkyProfile configured)
        {
            if (configured!=null) return configured;
            if (fallback==null)
            {
                fallback=Resources.Load<ProceduralSkyProfile>("ProceduralSkyProfile");
                if (fallback==null)
                {
                    fallback=ScriptableObject.CreateInstance<ProceduralSkyProfile>();
                    fallback.hideFlags=HideFlags.DontSave;
                    ownsFallback=true;
                }
            }
            return fallback;
        }
        private bool ownsFallback;
        public bool Apply(ProceduralSkyProfile configured, float hour, int overrideNight, float delta)
        {
            if (cameraOnly && camera == null) return false;
            var profile=ResolveProfile(configured);
            if (!profile.enableProceduralSky) { Restore(); return false; }
            if (material==null)
            {
                var shader=Resources.Load<Shader>("ProceduralCartoonSky");
                if (shader==null || !shader.isSupported) return false;
                material=new Material(shader) { hideFlags=HideFlags.DontSave, name="Procedural Sky (Runtime)" };
            }
            if (cameraOnly)
            {
                if (!cameraCaptured)
                {
                    cameraSkybox = camera.GetComponent<Skybox>();
                    if (cameraSkybox == null)
                    {
                        cameraSkybox = camera.gameObject.AddComponent<Skybox>();
                        addedCameraSkybox = true;
                    }
                    original = cameraSkybox.material;
                    originalSkyboxEnabled = !addedCameraSkybox && cameraSkybox.enabled;
                    originalClearFlags = camera.clearFlags;
                    cameraCaptured = true;
                }
                cameraSkybox.material = material;
                cameraSkybox.enabled = true;
                camera.clearFlags = CameraClearFlags.Skybox;
            }
            else if (RenderSettings.skybox!=material)
            {
                original=RenderSettings.skybox;
                RenderSettings.skybox=material;
            }
            int night=overrideNight>=0 ? overrideNight : Mathf.Max(0,ReadNight?.Invoke() ?? 1);
            var next=profile.ForNight(night);
            if (lastNight==int.MinValue || lastProfile!=profile)
            {
                from=target=next; elapsed=profile.transitionSeconds;
            }
            else if (lastNight!=night)
            {
                from=Current(profile); target=next; elapsed=0;
            }
            else target=next; // Inspector edits are visible live.
            lastNight=night; lastProfile=profile;
            elapsed+=Mathf.Max(0,delta);
            var p=profile.Evaluate(hour,Current(profile));
            material.SetColor("_Top",p.top); material.SetColor("_Middle",p.middle);
            material.SetColor("_Horizon",p.horizon); material.SetColor("_Cloud",p.cloud); material.SetColor("_Moon",p.moon);
            material.SetFloat("_MoonSize",p.moonSize); material.SetFloat("_CloudCoverage",p.coverage); material.SetFloat("_Stars",p.stars);
            material.SetFloat("_Night",ProceduralSkyProfile.NightWeight(hour));
            material.SetFloat("_CloudSpeed",profile.cloudSpeed); material.SetFloat("_CloudEdge",profile.cloudEdge);
            var net=NetworkManager.Singleton;
            material.SetFloat("_SkyTime",(float)(net!=null && net.IsListening ? net.ServerTime.Time : Time.timeAsDouble));
            float azimuth=(Mathf.Repeat(hour+6f,24f)-12f)*0.10f;
            var moon=new Vector3(Mathf.Sin(azimuth),0.55f,Mathf.Cos(azimuth)).normalized;
            material.SetVector("_MoonDir",new Vector4(moon.x,moon.y,moon.z,0));
            return true;
        }
        private ProceduralSkyPalette Current(ProceduralSkyProfile profile)
        {
            float t=profile.transitionSeconds<=0 ? 1 : Mathf.SmoothStep(0,1,elapsed/profile.transitionSeconds);
            return ProceduralSkyPalette.Lerp(from,target,t);
        }
        public void Restore()
        {
            if (cameraOnly)
            {
                if (cameraCaptured && camera != null)
                {
                    if (cameraSkybox != null && cameraSkybox.material == material)
                    {
                        cameraSkybox.material = original;
                        cameraSkybox.enabled = originalSkyboxEnabled;
                    }
                    if (camera.clearFlags == CameraClearFlags.Skybox) camera.clearFlags = originalClearFlags;
                }
                cameraCaptured = false;
            }
            else if (material!=null && RenderSettings.skybox==material) RenderSettings.skybox=original;
            original=null; lastNight=int.MinValue; lastProfile=null;
        }
        public void Dispose()
        {
            Restore();
            if (addedCameraSkybox && cameraSkybox != null) UnityEngine.Object.Destroy(cameraSkybox);
            if (material!=null) UnityEngine.Object.Destroy(material);
            if (ownsFallback && fallback!=null) UnityEngine.Object.Destroy(fallback);
            material=null; fallback=null;
        }
    }
}
