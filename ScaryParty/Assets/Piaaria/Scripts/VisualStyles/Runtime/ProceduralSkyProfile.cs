using System;
using UnityEngine;

namespace ScaryParty.Lighting
{
    [Serializable]
    public struct ProceduralSkyPalette
    {
        public Color top, middle, horizon, cloud, moon;
        [Range(0f,1f)] public float coverage, stars;
        [Range(0.01f,0.2f)] public float moonSize;
        public static ProceduralSkyPalette Make(string top, string mid, string horizon, string cloud, string moon, float coverage, float stars, float size)
        {
            return new ProceduralSkyPalette { top=C(top), middle=C(mid), horizon=C(horizon), cloud=C(cloud), moon=C(moon), coverage=coverage, stars=stars, moonSize=size };
        }
        private static Color C(string value) { ColorUtility.TryParseHtmlString(value, out var c); return c; }
        public static ProceduralSkyPalette Lerp(ProceduralSkyPalette a, ProceduralSkyPalette b, float t)
        {
            return new ProceduralSkyPalette { top=Color.Lerp(a.top,b.top,t), middle=Color.Lerp(a.middle,b.middle,t),
                horizon=Color.Lerp(a.horizon,b.horizon,t), cloud=Color.Lerp(a.cloud,b.cloud,t), moon=Color.Lerp(a.moon,b.moon,t),
                coverage=Mathf.Lerp(a.coverage,b.coverage,t), stars=Mathf.Lerp(a.stars,b.stars,t), moonSize=Mathf.Lerp(a.moonSize,b.moonSize,t) };
        }
    }

    [CreateAssetMenu(menuName="Scary Party/Visual Styles/Procedural Sky Profile", fileName="ProceduralSkyProfile")]
    public sealed class ProceduralSkyProfile : ScriptableObject
    {
        public bool enableProceduralSky = true;
        [Tooltip("Seconds for a change of night palette. Zero applies immediately.")]
        [Range(0f,15f)] public float transitionSeconds = 4f;
        [Range(0f,0.1f)] public float cloudSpeed = 0.008f;
        [Range(0f,1f)] public float cloudEdge = 0.16f;
        public ProceduralSkyPalette tutorial = ProceduralSkyPalette.Make("#222040","#69446B","#E5A17D","#765471","#FFE2B5",0.32f,0.35f,0.052f);
        public ProceduralSkyPalette night1 = ProceduralSkyPalette.Make("#0B1029","#30244E","#AA647B","#514061","#DFD8FF",0.43f,0.75f,0.065f);
        public ProceduralSkyPalette night2 = ProceduralSkyPalette.Make("#10152C","#263C4A","#658D7B","#304B52","#C5EFC7",0.58f,0.68f,0.080f);
        public ProceduralSkyPalette night3 = ProceduralSkyPalette.Make("#1A091D","#541A32","#BB483D","#67273B","#FF7659",0.68f,0.58f,0.10f);
        public ProceduralSkyPalette daylight = ProceduralSkyPalette.Make("#527DB9","#8EB4D8","#F5C9A2","#D5B4BF","#FFF0CA",0.36f,0f,0.05f);
        public ProceduralSkyPalette dusk = ProceduralSkyPalette.Make("#45466E","#A16079","#F6AB77","#8E6179","#FFE2B5",0.40f,0.25f,0.06f);
        public ProceduralSkyPalette ForNight(int number) => number <= 0 ? tutorial : number == 1 ? night1 : number == 2 ? night2 : night3;
        public static float NightWeight(float hour)
        {
            hour=Mathf.Repeat(hour,24f);
            return Mathf.Max(Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(17f,22f,hour)),
                1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(4f,7f,hour)));
        }
        public ProceduralSkyPalette Evaluate(float hour, ProceduralSkyPalette night)
        {
            hour=Mathf.Repeat(hour,24f);
            float duskWeight=Mathf.Max(Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(15f,19f,hour)),
                1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(5f,8f,hour)));
            return ProceduralSkyPalette.Lerp(ProceduralSkyPalette.Lerp(daylight,dusk,duskWeight),night,NightWeight(hour));
        }
    }
}
