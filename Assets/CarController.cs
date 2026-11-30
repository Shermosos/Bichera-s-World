using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public class CarController : MonoBehaviour
{
    [Header("Wheel Colliders")]
    public WheelCollider frontLeft;
    public WheelCollider frontRight;
    public WheelCollider rearLeft;
    public WheelCollider rearRight;

    [Header("Wheel Models")]
    public Transform frontLeftModel;
    public Transform frontRightModel;
    public Transform rearLeftModel;
    public Transform rearRightModel;

    [Header("Input System")]
    public InputActionReference moveAction;
    public InputActionReference handbrakeAction;

    [Header("Car Settings")]
    public float motorForce = 2000f;
    public float brakeForce = 4000f;
    public float maxSteerAngle = 30f;
    [SerializeField, Min(1f)] private float velocidadMaxima = 18f;
    [SerializeField] private bool ajustarAlSueloAlIniciar;

    [Header("Audio")]
    [SerializeField] private AudioClip sonidoMotor;

    [Header("Center Of Mass")]
    public Transform centerOfMass;

    private Rigidbody rb;
    private AudioSource audioMotor;

    private float acceleration;
    private float steering;
    private bool handbrake;
    private bool ocupado;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (ajustarAlSueloAlIniciar)
            AjustarAlSuelo();

        if (centerOfMass != null)
        {
            rb.centerOfMass =
                transform.InverseTransformPoint(centerOfMass.position);
        }
        else
        {
            rb.centerOfMass = new Vector3(0f, 0.45f, 0f);
        }

        if (frontLeftModel == null)
            frontLeftModel = transform.Find("Wheel (2)");
        if (frontRightModel == null)
            frontRightModel = transform.Find("Wheel");
        if (rearLeftModel == null)
            rearLeftModel = transform.Find("Wheel (3)");
        if (rearRightModel == null)
            rearRightModel = transform.Find("Wheel (1)");

        frontLeft = PrepararRueda(frontLeft, frontLeftModel);
        frontRight = PrepararRueda(frontRight, frontRightModel);
        rearLeft = PrepararRueda(rearLeft, rearLeftModel);
        rearRight = PrepararRueda(rearRight, rearRightModel);

        if (frontLeft == null || frontRight == null || rearLeft == null || rearRight == null)
        {
            Debug.LogError("La Pickup necesita los cuatro modelos de rueda para configurar la suspensión.", this);
            enabled = false;
            return;
        }

        if (sonidoMotor != null)
        {
            audioMotor = gameObject.AddComponent<AudioSource>();
            audioMotor.playOnAwake = false;
            audioMotor.loop = true;
            audioMotor.clip = sonidoMotor;
            audioMotor.volume = 0.35f;
            audioMotor.spatialBlend = 1f;
            audioMotor.minDistance = 9f;
            audioMotor.maxDistance = 30f;
            audioMotor.dopplerLevel = 0f;
        }
    }

    private void AjustarAlSuelo()
    {
        Vector3 origen = transform.position + Vector3.up * 15f;
        if (ProyectilEnergia.BuscarImpacto(origen, Vector3.down, 60f, transform, null, out RaycastHit suelo))
            rb.position = suelo.point + Vector3.up * 0.18f;
    }

    private WheelCollider PrepararRueda(WheelCollider rueda, Transform modelo)
    {
        if (rueda != null || modelo == null)
            return rueda;

        GameObject soporte = new GameObject("Suspensión " + modelo.name);
        soporte.transform.SetParent(transform, false);
        soporte.transform.localPosition = modelo.localPosition + Vector3.up * 0.12f;
        rueda = soporte.AddComponent<WheelCollider>();
        rueda.radius = 0.38f;
        rueda.mass = 28f;
        rueda.suspensionDistance = 0.24f;
        rueda.forceAppPointDistance = 0.15f;
        JointSpring suspension = rueda.suspensionSpring;
        suspension.spring = 26000f;
        suspension.damper = 4200f;
        rueda.suspensionSpring = suspension;
        return rueda;
    }

    public void CambiarOcupacion(bool tieneConductor)
    {
        ocupado = tieneConductor;
        acceleration = 0f;
        steering = 0f;
        handbrake = false;

        if (audioMotor == null)
            return;

        if (ocupado)
            audioMotor.Play();
        else
            audioMotor.Stop();
    }

    private void OnEnable()
    {
        if (moveAction != null)
            moveAction.action.Enable();

        if (handbrakeAction != null)
            handbrakeAction.action.Enable();
    }

    private void OnDisable()
    {
        if (audioMotor != null)
            audioMotor.Stop();

        if (moveAction != null)
            moveAction.action.Disable();

        if (handbrakeAction != null)
            handbrakeAction.action.Disable();
    }

    private void Update()
    {
        if (!ocupado)
            return;

        Keyboard teclado = Keyboard.current;
        if (moveAction != null)
        {
            Vector2 input = moveAction.action.ReadValue<Vector2>();

            acceleration = input.y;
            steering = input.x;
        }
        else
        {
            acceleration = (teclado?.wKey.isPressed == true ? 1f : 0f)
                - (teclado?.sKey.isPressed == true ? 1f : 0f);
            steering = (teclado?.dKey.isPressed == true ? 1f : 0f)
                - (teclado?.aKey.isPressed == true ? 1f : 0f);
        }

        handbrake = handbrakeAction != null
            ? handbrakeAction.action.IsPressed()
            : teclado?.spaceKey.isPressed == true;

        if (audioMotor != null)
        {
            float velocidad = rb.linearVelocity.magnitude / velocidadMaxima;
            float intensidad = Mathf.Clamp01(velocidad * 0.7f + Mathf.Abs(acceleration) * 0.3f);
            float tonoObjetivo = Mathf.Lerp(0.75f, 1.2f, intensidad);
            audioMotor.pitch = Mathf.MoveTowards(audioMotor.pitch, tonoObjetivo, 2f * Time.deltaTime);
        }
    }

    private void FixedUpdate()
    {
        // Motor trasero
        bool frenando = !ocupado || handbrake;
        float velocidadLongitudinal = Vector3.Dot(rb.linearVelocity, transform.forward);
        bool limitaMotor = Mathf.Abs(velocidadLongitudinal) >= velocidadMaxima &&
            velocidadLongitudinal * acceleration > 0f;
        float parMotor = frenando || limitaMotor ? 0f : acceleration * motorForce;
        rearLeft.motorTorque = parMotor;
        rearRight.motorTorque = parMotor;

        // Dirección delantera
        float factorDireccion = Mathf.Lerp(1f, 0.45f, Mathf.Abs(velocidadLongitudinal) / velocidadMaxima);
        float steerAngle = steering * maxSteerAngle * factorDireccion;

        frontLeft.steerAngle = steerAngle;
        frontRight.steerAngle = steerAngle;

        // Frenado
        float brake = frenando ? brakeForce : 0f;

        frontLeft.brakeTorque = brake;
        frontRight.brakeTorque = brake;
        rearLeft.brakeTorque = brake;
        rearRight.brakeTorque = brake;

        // Actualizar ruedas visuales
        UpdateWheel(frontLeft, frontLeftModel);
        UpdateWheel(frontRight, frontRightModel);
        UpdateWheel(rearLeft, rearLeftModel);
        UpdateWheel(rearRight, rearRightModel);
    }

    private void UpdateWheel(WheelCollider wheel, Transform model)
    {
        if (wheel == null || model == null)
            return;

        wheel.GetWorldPose(out Vector3 position, out Quaternion rotation);

        model.position = position;
        model.rotation = rotation;
    }
}
