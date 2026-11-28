using UnityEngine;
using UnityEngine.InputSystem;

public class MontajeVehiculo : MonoBehaviour
{
    [Header("VEHICULO")]
    public MonoBehaviour carController;
    public Transform driverSeat;
    public Transform exitPoint;

    [Header("PERSONAJE")]
    public CharacterController characterController;
    public GameObject playerModel;
    public PlayerController playerMovement;

    [Header("CAMARA")]
    public Transform playerCamera;
    public PrimeraPersona primeraPersona;
    public Transform carCameraPosition;

    [Header("INPUT SYSTEM")]
    public InputActionReference interactAction;

    [Header("CONFIGURACION")]
    public float enterDistance = 3f;
    public float cameraSpeed = 5f;

    private bool insideCar = false;

    private void Start()
    {
        if (carController != null)
            carController.enabled = false;
    }

    private void OnEnable()
    {
        if (interactAction != null)
            interactAction.action.Enable();
    }

    private void OnDisable()
    {
        if (interactAction != null)
            interactAction.action.Disable();
    }

    private void Update()
    {
        if (interactAction == null || carController == null)
            return;

        if (interactAction.action.WasPressedThisFrame())
        {
            if (!insideCar)
            {
                float distance = Vector3.Distance(
                    transform.position,
                    carController.transform.position
                );

                if (distance <= enterDistance)
                    EnterCar();
            }
            else
            {
                ExitCar();
            }
        }
    }

    private void EnterCar()
    {
        if (driverSeat == null || characterController == null)
            return;

        insideCar = true;

        if (playerMovement != null)
            playerMovement.enabled = false;

        if (primeraPersona != null)
            primeraPersona.enabled = false;

        characterController.enabled = false;

        transform.SetPositionAndRotation(
            driverSeat.position,
            driverSeat.rotation
        );

        if (playerModel != null)
            playerModel.SetActive(false);

        carController.enabled = true;
    }

    private void ExitCar()
    {
        if (exitPoint == null)
            return;

        insideCar = false;

        transform.SetPositionAndRotation(
            exitPoint.position,
            exitPoint.rotation
        );

        if (playerModel != null)
            playerModel.SetActive(true);

        characterController.enabled = true;

        if (playerMovement != null)
            playerMovement.enabled = true;

        carController.enabled = false;

        if (primeraPersona != null)
            primeraPersona.enabled = true;
    }

    private void LateUpdate()
    {
        if (!insideCar || playerCamera == null || carCameraPosition == null)
            return;

        playerCamera.position = Vector3.Lerp(
            playerCamera.position,
            carCameraPosition.position,
            cameraSpeed * Time.deltaTime
        );

        playerCamera.rotation = Quaternion.Slerp(
            playerCamera.rotation,
            carCameraPosition.rotation,
            cameraSpeed * Time.deltaTime
        );
    }
}