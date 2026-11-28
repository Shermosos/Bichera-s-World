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
    public float enterDistance = 6f;
    public float cameraSpeed = 5f;
    public bool mostrarDebug = true;

    private bool insideCar = false;

    // Para restaurar la camara al salir
    private Vector3 camLocalPos;
    private Quaternion camLocalRot;

    // Para ocultar al personaje sin desactivar este objeto
    private Renderer[] renderers;
    private Collider[] colliders;

    private void Start()
    {
        if (carController != null)
            carController.enabled = false;

        if (playerCamera != null)
        {
            camLocalPos = playerCamera.localPosition;
            camLocalRot = playerCamera.localRotation;
        }

        if (playerModel != null)
        {
            renderers = playerModel.GetComponentsInChildren<Renderer>(true);
            colliders = playerModel.GetComponentsInChildren<Collider>(true);
        }

        if (mostrarDebug)
        {
            Debug.Log("[Montaje] Script activo en el objeto: " + gameObject.name);

            if (interactAction == null)
                Debug.LogWarning("[Montaje] Interact Action NO esta asignada.");
            else
                Debug.Log("[Montaje] Accion: " + interactAction.action.name
                    + " | Mapa: " + interactAction.action.actionMap.name
                    + " | Archivo: " + interactAction.action.actionMap.asset.name
                    + " | Habilitada: " + interactAction.action.enabled);

            if (carController == null) Debug.LogWarning("[Montaje] Car Controller NO asignado.");
            if (driverSeat == null) Debug.LogWarning("[Montaje] Driver Seat NO asignado.");
            if (exitPoint == null) Debug.LogWarning("[Montaje] Exit Point NO asignado.");
            if (characterController == null) Debug.LogWarning("[Montaje] Character Controller NO asignado.");
        }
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

        if (!interactAction.action.WasPressedThisFrame())
            return;

        if (!insideCar)
        {
            float distCoche = Vector3.Distance(transform.position, carController.transform.position);
            float distAsiento = driverSeat != null
                ? Vector3.Distance(transform.position, driverSeat.position)
                : float.MaxValue;
            float distance = Mathf.Min(distCoche, distAsiento);

            if (mostrarDebug)
                Debug.Log("[Montaje] E pulsada. Distancia = " + distance.ToString("F2")
                    + " | Maxima permitida = " + enterDistance);

            if (distance <= enterDistance)
                EnterCar();
            else if (mostrarDebug)
                Debug.Log("[Montaje] Demasiado lejos del coche.");
        }
        else
        {
            if (mostrarDebug) Debug.Log("[Montaje] E pulsada dentro del coche: salgo.");
            ExitCar();
        }
    }

    private void EnterCar()
    {
        if (driverSeat == null || characterController == null)
        {
            Debug.LogWarning("[Montaje] Falta Driver Seat o Character Controller.");
            return;
        }

        insideCar = true;

        if (playerMovement != null)
            playerMovement.enabled = false;

        if (primeraPersona != null)
            primeraPersona.enabled = false;

        // El CharacterController debe estar desactivado antes de teletransportar
        characterController.enabled = false;

        transform.SetPositionAndRotation(driverSeat.position, driverSeat.rotation);

        SetPlayerModelVisible(false);

        carController.enabled = true;

        if (mostrarDebug) Debug.Log("[Montaje] Has entrado en el coche.");
    }

    private void ExitCar()
    {
        if (exitPoint == null)
        {
            Debug.LogWarning("[Montaje] Falta Exit Point.");
            return;
        }

        insideCar = false;

        // Primero apagamos el coche y despues activamos al jugador
        // (por si ambos comparten la accion Move)
        carController.enabled = false;

        // Salir de pie, sin inclinacion
        transform.SetPositionAndRotation(
            exitPoint.position,
            Quaternion.Euler(0f, exitPoint.eulerAngles.y, 0f)
        );

        SetPlayerModelVisible(true);

        // Devolver la camara a su sitio original
        if (playerCamera != null)
        {
            playerCamera.localPosition = camLocalPos;
            playerCamera.localRotation = camLocalRot;
        }

        characterController.enabled = true;

        if (playerMovement != null)
            playerMovement.enabled = true;

        if (primeraPersona != null)
            primeraPersona.enabled = true;

        if (mostrarDebug) Debug.Log("[Montaje] Has salido del coche.");
    }

    // Oculta/muestra al personaje SIN desactivar el GameObject
    // (si lo desactivaramos, este script dejaria de funcionar)
    private void SetPlayerModelVisible(bool visible)
    {
        if (renderers != null)
            foreach (Renderer r in renderers)
                if (r != null) r.enabled = visible;

        if (colliders != null)
            foreach (Collider c in colliders)
                if (c != null && c != characterController) c.enabled = visible;
    }

    private void LateUpdate()
    {
        if (!insideCar)
            return;

        // El personaje sigue al asiento mientras el coche se mueve
        if (driverSeat != null)
            transform.SetPositionAndRotation(driverSeat.position, driverSeat.rotation);

        if (playerCamera == null || carCameraPosition == null)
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