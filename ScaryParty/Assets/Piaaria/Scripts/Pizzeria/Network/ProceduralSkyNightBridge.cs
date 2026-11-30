using ScaryParty.Lighting;
using UnityEngine;

namespace ScaryParty.Pizzeria.Network
{
    internal static class ProceduralSkyNightBridge
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bind()
        {
            ProceduralSkyRuntime.ReadNight = ReadNight;
        }
        private static int ReadNight()
        {
            var net=PizzeriaNetworkState.Instance;
            return net!=null && net.IsSpawned ? net.NightState.Value.NightNumber : 1;
        }
    }
}
