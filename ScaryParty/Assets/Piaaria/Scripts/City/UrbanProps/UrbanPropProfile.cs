using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    /// <summary>
    /// Perfil parametrizável de posicionamento e densidade de mobiliário urbano.
    /// </summary>
    [CreateAssetMenu(fileName = "UrbanPropProfile", menuName = "ScaryParty/City/Urban/Street Prop Profile")]
    public class UrbanPropProfile : ScriptableObject
    {
        [Header("Ativação")]
        public bool enabled = true;
        [Range(0f, 2f)]
        [Tooltip("Multiplicador global de densidade (0.5 para baixa densidade).")]
        public float densityMultiplier = 1.0f;

        [Header("Faixa Pedestre Livre")]
        [Tooltip("Largura mínima livre contínua na calçada para passagem de pedestres/entregas (m).")]
        [Range(0.8f, 3.0f)]
        public float minWalkableSidewalkCorridor = 1.20f;
        [Tooltip("Recuo máximo em bordas livres de lote quando a calçada é estreita (m).")]
        [Range(0f, 3.0f)]
        public float maxLotRecessDepth = 1.6f;

        [Header("Ponto de Ônibus")]
        public bool enableBusStops = true;
        public bool preferAvenuesForBusStops = true;
        [Min(20f)] public float busStopMinSpacing = 45f;
        [Min(25f)] public float busStopMaxSpacing = 75f;
        [Min(4f)] public float busStopMinIntersectionDistance = 11f;
        [Min(2f)] public float busStopMinDoorDistance = 4.5f;
        [Range(1, 30)] public int maxBusStopsPerCity = 14;

        [Header("Bicicletário")]
        public bool enableBikeRacks = true;
        [Min(4f)] public float bikeRackMinSpacing = 12f;
        [Min(3f)] public float bikeRackMinCornerDistance = 6f;
        [Range(1, 40)] public int maxBikeRacksPerCity = 18;

        [Header("Placas de Rua")]
        public bool enableStreetSigns = true;
        public bool generate3DStreetNameText = true;
        [Range(1, 4)] public int maxStreetSignsPerIntersection = 2;
        [Min(1f)] public float streetSignCornerOffset = 1.0f;

        [Header("Placas de Trânsito")]
        public bool enableTrafficSigns = true;
        [Min(5f)] public float trafficSignApproachDistance = 10f;
        [Min(2f)] public float trafficSignMinSpacingFromLights = 3.5f;
        [Range(0f, 1f)] public float trafficSignPlacementProbability = 0.65f;

        [Header("Semáforo Funcional")]
        public bool useUrbanTrafficLightVisual = true;

        [Header("Performance")]
        public bool castShadowsOnSmallProps = false;

        [Header("Catálogo de Nomes de Rua (Determinístico)")]
        public List<string> streetNames = new List<string>
        {
            "Av. Central",
            "Av. da Pizzaria",
            "Av. do Comércio",
            "Av. das Palmeiras",
            "Rua das Oliveiras",
            "Rua do Forno",
            "Rua da Meia-Noite",
            "Rua dos Pinheiros",
            "Rua Bela Vista",
            "Rua da Praça",
            "Rua da Quadra",
            "Rua São Lourenço",
            "Rua das Flores",
            "Rua do Mirante",
            "Alameda dos Ipês",
            "Alameda do Sol",
            "Travessa do Moinho",
            "Travessa da Lua",
            "Rua Sete de Setembro",
            "Rua XV de Novembro",
            "Rua Dom Pedro",
            "Rua Santa Clara",
            "Rua Monte Verde",
            "Rua Porto Alegre"
        };
    }
}
