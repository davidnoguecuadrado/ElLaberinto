using UnityEngine;
using System;

public class PlayerMovementManager : MonoBehaviour
{
    public enum MovementMode { Free, Click }

    [Header("Modo inicial")]
    [SerializeField] private MovementMode startMode = MovementMode.Free;

    [Header("Componentes a gestionar (opcional, se autorrellenan)")]
    [SerializeField] private FreePlayerActions freeController;
    [SerializeField] private ClickMovement clickController;

    [Header("Entrada")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Space;

    public MovementMode Mode { get; private set; }

    // Compatibles y claros para otros scripts:
    public bool freemove => Mode == MovementMode.Free;
    public bool clickmove => Mode == MovementMode.Click;

    // Evento por si quieres reaccionar en UI/animaciones
    public event Action<MovementMode> OnModeChanged;

    void OnValidate()
    {
        if (freeController == null) freeController = GetComponent<FreePlayerActions>();
        if (clickController == null) clickController = GetComponent<ClickMovement>();
    }

    void Awake()
    {
        if (freeController == null) freeController = GetComponent<FreePlayerActions>();
        if (clickController == null) clickController = GetComponent<ClickMovement>();
    }

    void Start()
    {
        SetMode(startMode, notify: false);
        ApplyMode();   // asegura el estado de los componentes al inicio
        Notify();
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            ToggleMode();
    }

    public void ToggleMode()
    {
        SetMode(Mode == MovementMode.Free ? MovementMode.Click : MovementMode.Free);
    }

    public void SetMode(MovementMode newMode, bool notify = true)
    {
        if (Mode == newMode) return;
        Mode = newMode;
        ApplyMode();
        if (notify) Notify();
    }

    private void ApplyMode()
    {
        // Activa solo el controlador correspondiente
        if (freeController != null) freeController.enabled = (Mode == MovementMode.Free);
        if (clickController != null) clickController.enabled = (Mode == MovementMode.Click);
    }

    private void Notify()
    {
        OnModeChanged?.Invoke(Mode);
        Debug.Log($"[PlayerMovementManager] Modo: {Mode}");
    }
}
