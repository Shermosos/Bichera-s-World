using UnityEngine;
using UnityEngine.InputSystem;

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

    [Header("Center Of Mass")]
    public Transform centerOfMass;

    private Rigidbody rb;

    private float acceleration;
    private float steering;
    private bool handbrake;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (centerOfMass != null)
        {
            rb.centerOfMass =
                transform.InverseTransformPoint(centerOfMass.position);
        }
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
        if (moveAction != null)
            moveAction.action.Disable();

        if (handbrakeAction != null)
            handbrakeAction.action.Disable();
    }

    private void Update()
    {
        if (moveAction != null)
        {
            Vector2 input = moveAction.action.ReadValue<Vector2>();

            acceleration = input.y;
            steering = input.x;
        }

        if (handbrakeAction != null)
        {
            handbrake = handbrakeAction.action.IsPressed();
        }
    }

    private void FixedUpdate()
    {
        // Motor trasero
        rearLeft.motorTorque = acceleration * motorForce;
        rearRight.motorTorque = acceleration * motorForce;

        // Dirección delantera
        float steerAngle = steering * maxSteerAngle;

        frontLeft.steerAngle = steerAngle;
        frontRight.steerAngle = steerAngle;

        // Frenado
        float brake = handbrake ? brakeForce : 0f;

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