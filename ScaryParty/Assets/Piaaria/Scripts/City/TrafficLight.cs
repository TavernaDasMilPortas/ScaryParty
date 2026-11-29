using UnityEngine;

/// <summary>
/// Traffic light component that cycles through Red, Yellow, Green states.
/// Changes the color of its light sphere using MaterialPropertyBlock.
/// Integrates with TrafficManager for vehicle stop/go decisions.
/// </summary>
public class TrafficLight : MonoBehaviour
{
    public enum TrafficLightState { Red, Yellow, Green }

    [Header("State")]
    public TrafficLightState currentState = TrafficLightState.Green;

    [Header("Timing")]
    [Tooltip("Duration of green light in seconds")]
    public float greenDuration = 5f;
    [Tooltip("Duration of yellow light in seconds")]
    public float yellowDuration = 2f;
    [Tooltip("Duration of red light in seconds")]
    public float redDuration = 5f;

    [Header("Integration")]
    [Tooltip("Edge IDs controlled by this traffic light (vehicles on these edges check this light)")]
    public IntersectionTrafficController controller;
    public int[] controlledEdgeIds;

    [Tooltip("0 = Grupo A (Norte/Sul), 1 = Grupo B (Leste/Oeste)")]
    public int signalGroupIndex = 0;

    [Tooltip("Centro geométrico da interseção e raio da linha de retenção")]
    public Vector3 intersectionCenter;
    public float stopLineRadius = 6.5f;

    [Tooltip("Paired traffic light that runs perpendicular (when this is green, pair is red)")]
    public TrafficLight pairedLight;

    public static readonly System.Collections.Generic.List<TrafficLight> ActiveLights =
        new System.Collections.Generic.List<TrafficLight>();

    private Renderer _lightRenderer;
    private Renderer _redLensRenderer;
    private Renderer _yellowLensRenderer;
    private Renderer _greenLensRenderer;
    private bool _multiLensMode;
    private bool _hasRenderedInitial;
    private TrafficLightState _lastRenderedState;
    private MaterialPropertyBlock _propBlock;
    private float _timer;
    private float _timeOffset;

    private static readonly int MainColorShaderId = Shader.PropertyToID("_MainColor");
    private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorShaderId = Shader.PropertyToID("_Color");
    private static readonly int UseEmissionShaderId = Shader.PropertyToID("_UseEmission");
    private static readonly int EmissionColorShaderId = Shader.PropertyToID("_EmissionColor");

    private void OnEnable()
    {
        if (!ActiveLights.Contains(this))
            ActiveLights.Add(this);
    }

    private void OnDisable()
    {
        ActiveLights.Remove(this);
    }

    /// <summary>
    /// Returns true if the traffic light is currently green or yellow (vehicles may pass).
    /// </summary>
    public bool IsGreen => currentState == TrafficLightState.Green;

    /// <summary>
    /// Returns true if the traffic light is currently yellow (vehicles should prepare to stop).
    /// </summary>
    public bool IsYellow => currentState == TrafficLightState.Yellow;

    /// <summary>
    /// Returns true if the traffic light is currently red (vehicles must stop).
    /// </summary>
    public bool IsRed => currentState == TrafficLightState.Red;

    /// <summary>
    /// Sets up the traffic light with its light renderer and time offset.
    /// </summary>
    public void Setup(Renderer lightRenderer, float timeOffset)
    {
        _multiLensMode = false;
        _lightRenderer = lightRenderer;
        _redLensRenderer = null;
        _yellowLensRenderer = null;
        _greenLensRenderer = null;
        _timeOffset = timeOffset;
        _propBlock = new MaterialPropertyBlock();
        _timer = timeOffset;
        _hasRenderedInitial = false;
        UpdateVisual();
    }

    /// <summary>
    /// Extended setup that also assigns controlled edges and optionally a paired light.
    /// </summary>
    public void Setup(Renderer lightRenderer, float timeOffset, int[] edgeIds, int groupIndex = 0, Vector3 center = default, float stopRadius = 6.5f)
    {
        controlledEdgeIds = edgeIds;
        signalGroupIndex = groupIndex;
        intersectionCenter = center == default && controller != null ? controller.transform.position : center;
        stopLineRadius = Mathf.Max(3f, stopRadius);
        Setup(lightRenderer, timeOffset);
    }

    /// <summary>
    /// Setup para o modelo urbano de 3 lentes (vermelho, amarelo e verde separados),
    /// preservando integralmente o controle lógico do cruzamento.
    /// </summary>
    public void SetupMultiLens(
        Renderer redLens,
        Renderer yellowLens,
        Renderer greenLens,
        float timeOffset,
        int[] edgeIds,
        int groupIndex = 0,
        Vector3 center = default,
        float stopRadius = 6.5f)
    {
        controlledEdgeIds = edgeIds;
        signalGroupIndex = groupIndex;
        intersectionCenter = center == default && controller != null ? controller.transform.position : center;
        stopLineRadius = Mathf.Max(3f, stopRadius);
        _multiLensMode = redLens != null && yellowLens != null && greenLens != null;
        _redLensRenderer = redLens;
        _yellowLensRenderer = yellowLens;
        _greenLensRenderer = greenLens;
        _lightRenderer = redLens != null ? redLens : (yellowLens != null ? yellowLens : greenLens);
        _timeOffset = timeOffset;
        _propBlock = new MaterialPropertyBlock();
        _timer = timeOffset;
        _hasRenderedInitial = false;
        UpdateVisual();
    }

    private void Update()
    {
        if (controller != null)
        {
            UpdateVisual();
            return;
        }

        _timer += Time.deltaTime;
        float cycleDuration = greenDuration + yellowDuration + redDuration;
        float cycleTime = _timer % cycleDuration;

        TrafficLightState newState;
        if (cycleTime < greenDuration)
            newState = TrafficLightState.Green;
        else if (cycleTime < greenDuration + yellowDuration)
            newState = TrafficLightState.Yellow;
        else
            newState = TrafficLightState.Red;

        if (newState != currentState)
        {
            currentState = newState;
            UpdateVisual();
        }
    }

    /// <summary>
    /// Checks if this traffic light controls the given edge.
    /// Used by TrafficVehicle to decide whether to stop.
    /// </summary>
    public bool ControlsEdge(int edgeId)
    {
        if (controlledEdgeIds == null) return false;
        for (int i = 0; i < controlledEdgeIds.Length; i++)
        {
            if (controlledEdgeIds[i] == edgeId) return true;
        }
        return false;
    }

    private void UpdateVisual()
    {
        if (_propBlock == null) return;
        if (_hasRenderedInitial && currentState == _lastRenderedState) return;

        if (_multiLensMode)
        {
            ApplyLensVisual(_redLensRenderer, currentState == TrafficLightState.Red, new Color(1.0f, 0.14f, 0.10f), new Color(0.24f, 0.06f, 0.06f));
            ApplyLensVisual(_yellowLensRenderer, currentState == TrafficLightState.Yellow, new Color(1.0f, 0.84f, 0.12f), new Color(0.24f, 0.20f, 0.06f));
            ApplyLensVisual(_greenLensRenderer, currentState == TrafficLightState.Green, new Color(0.14f, 0.96f, 0.26f), new Color(0.06f, 0.22f, 0.08f));
            _lastRenderedState = currentState;
            _hasRenderedInitial = true;
            return;
        }

        if (_lightRenderer == null) return;

        Color color;
        switch (currentState)
        {
            case TrafficLightState.Green: color = Color.green; break;
            case TrafficLightState.Yellow: color = Color.yellow; break;
            case TrafficLightState.Red: color = Color.red; break;
            default: color = Color.white; break;
        }

        _propBlock.Clear();
        _propBlock.SetColor(MainColorShaderId, color);
        _propBlock.SetColor(ColorShaderId, color);
        _propBlock.SetColor(BaseColorShaderId, color);
        _propBlock.SetFloat(UseEmissionShaderId, 1f);
        _propBlock.SetColor(EmissionColorShaderId, color * 2f);
        _lightRenderer.SetPropertyBlock(_propBlock);
        _lastRenderedState = currentState;
        _hasRenderedInitial = true;
    }

    private void ApplyLensVisual(Renderer lensRenderer, bool isActive, Color activeColor, Color inactiveColor)
    {
        if (lensRenderer == null) return;
        _propBlock.Clear();
        Color baseCol = isActive ? activeColor : inactiveColor;
        _propBlock.SetColor(MainColorShaderId, baseCol);
        _propBlock.SetColor(BaseColorShaderId, baseCol);
        _propBlock.SetColor(ColorShaderId, baseCol);
        _propBlock.SetFloat(UseEmissionShaderId, isActive ? 1f : 0f);
        _propBlock.SetColor(EmissionColorShaderId, isActive ? activeColor * 2.2f : Color.black);
        lensRenderer.SetPropertyBlock(_propBlock);
    }
}
