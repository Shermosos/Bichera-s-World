using UnityEngine;
using UnityEngine.InputSystem;

public class PrimeraPersona : MonoBehaviour
{
    public Transform camara;
    public float sensibilidad = 0.2f;
    [SerializeField] private CapsuleCollider capsulaCamara;

    private float rotacionX = 0f;
    private Vector3 offsetCamara;
    private float parteSuperiorCapsula;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;

        if (capsulaCamara != null)
        {
            offsetCamara = transform.InverseTransformPoint(camara.position);
            parteSuperiorCapsula = capsulaCamara.center.y + capsulaCamara.height / 2f;
        }
    }

    void Update()
    {
        if (Mouse.current == null)
            return;

        float ratonX = Mouse.current.delta.x.ReadValue() * sensibilidad;
        float ratonY = Mouse.current.delta.y.ReadValue() * sensibilidad;

        transform.Rotate(Vector3.up * ratonX);

        rotacionX -= ratonY;
        rotacionX = Mathf.Clamp(rotacionX, -90f, 90f);

        camara.rotation = Quaternion.Euler(rotacionX, transform.eulerAngles.y, 0f);
    }

    void LateUpdate()
    {
        if (capsulaCamara == null)
        {
            camara.position = transform.position;
            return;
        }

        Vector3 posicion = offsetCamara;
        posicion.y += capsulaCamara.center.y + capsulaCamara.height / 2f - parteSuperiorCapsula;
        camara.position = transform.TransformPoint(posicion);
    }
}
