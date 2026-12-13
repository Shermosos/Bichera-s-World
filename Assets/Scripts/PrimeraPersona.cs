using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-10)]
public class PrimeraPersona : MonoBehaviour
{
    public Transform camara;
    public float sensibilidad = 0.2f;
    [SerializeField] private CapsuleCollider capsulaCamara;

    private float rotacionX = 0f;
    private float rotacionXZombi;
    private float alturaOjosZombi;
    private Transform zombiCamara;
    private PlayerController jugador;
    private Vector3 offsetCamara;
    private float parteSuperiorCapsula;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        jugador = GetComponent<PlayerController>();

        if (capsulaCamara != null)
        {
            offsetCamara = transform.InverseTransformPoint(camara.position);
            parteSuperiorCapsula = capsulaCamara.center.y + capsulaCamara.height / 2f;
        }
    }

    void Update()
    {
        if (jugador != null && jugador.Muerto)
            return;

        ActualizarObjetivoCamara();
        if (Mouse.current == null)
            return;

        float ratonX = Mouse.current.delta.x.ReadValue() * sensibilidad;
        float ratonY = Mouse.current.delta.y.ReadValue() * sensibilidad;

        if (zombiCamara != null)
        {
            if (jugador.EsCiudadanoControlado)
                jugador.SolicitarGiro(ratonX);
            else
                zombiCamara.Rotate(Vector3.up * ratonX, Space.World);
            rotacionXZombi = Mathf.Clamp(rotacionXZombi - ratonY, -85f, 85f);
            return;
        }

        if (jugador != null)
            jugador.SolicitarGiro(ratonX);
        else
            transform.Rotate(Vector3.up * ratonX);

        rotacionX -= ratonY;
        rotacionX = Mathf.Clamp(rotacionX, -90f, 90f);
    }

    void LateUpdate()
    {
        if (jugador != null && jugador.Muerto)
            return;

        ActualizarObjetivoCamara();
        if (zombiCamara != null)
        {
            bool ciudadano = jugador.EsCiudadanoControlado;
            float escala = ciudadano ? zombiCamara.lossyScale.y : 1f;
            float avance = ciudadano ? 0.28f : 0.38f;
            Vector3 ojos = zombiCamara.position + Vector3.up * (alturaOjosZombi * escala) +
                zombiCamara.forward * (avance * escala);
            camara.SetPositionAndRotation(ojos, Quaternion.Euler(rotacionXZombi, zombiCamara.eulerAngles.y, 0f));
            return;
        }

        Quaternion rotacion = Quaternion.Euler(rotacionX, transform.eulerAngles.y, 0f);
        if (capsulaCamara == null)
        {
            camara.SetPositionAndRotation(transform.position, rotacion);
            return;
        }

        Vector3 posicion = offsetCamara;
        posicion.y += capsulaCamara.center.y + capsulaCamara.height / 2f - parteSuperiorCapsula;
        camara.SetPositionAndRotation(transform.TransformPoint(posicion), rotacion);
    }

    private void ActualizarObjetivoCamara()
    {
        Transform objetivo = jugador != null ? jugador.ZombiControlado : null;
        if (objetivo == zombiCamara)
            return;

        zombiCamara = objetivo;
        rotacionXZombi = 0f;
        if (zombiCamara == null)
            return;

        float altura = zombiCamara.position.y + 1.6f;
        Animator animadorZombi = zombiCamara.GetComponentInChildren<Animator>();
        if (animadorZombi != null && animadorZombi.avatar != null &&
            animadorZombi.avatar.isValid && animadorZombi.isHuman)
        {
            Transform cabeza = animadorZombi.GetBoneTransform(HumanBodyBones.Head);
            if (cabeza != null)
                altura = cabeza.position.y + 0.1f;
        }
        else
        {
            Renderer cuerpo = zombiCamara.GetComponentInChildren<SkinnedMeshRenderer>();
            if (cuerpo != null)
                altura = cuerpo.bounds.max.y - 0.12f;
        }

        alturaOjosZombi = altura - zombiCamara.position.y;
        if (jugador.EsCiudadanoControlado)
            alturaOjosZombi /= zombiCamara.lossyScale.y;
    }
}
