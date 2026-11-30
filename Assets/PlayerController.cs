using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    public float velocidad = 5f;
    public float velocidadAcelerada = 10f;
    [SerializeField, Min(0f)] private float velocidadZombiControlado = 2.5f;

    private const float DuracionControlZombi = 20f;
    public Transform ZombiControlado { get; private set; }
    public int SegundosControlRestantes => Mathf.CeilToInt(tiempoControlRestante);
    private float tiempoControlRestante;
    private Animator animadorZombiControlado;
    private bool movimientoRaizZombi;
    public bool DentroVehiculo { get; private set; }
    private readonly List<SkinnedMeshRenderer> mallasOcultasDuranteControl = new();

    [Header("Agacharse")]
    public float alturaAgachado = 1f;

    [Header("Resistencia")]
    public float resistenciaMaxima = 100f;
    public float resistencia = 100f;
    public float consumoResistencia = 20f;
    public float recuperacionResistencia = 15f;

    [Header("Interfaz")]
    public Slider barraResistencia;
    public Image rellenoBarra;

    [Header("Animación")]
    [SerializeField] private Animator animador;

    private static readonly int Reposo = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Caminar = Animator.StringToHash("Base Layer.Walking Left Turn");
    private static readonly int Correr = Animator.StringToHash("Base Layer.Fast Run");

    private CapsuleCollider capsula;
    private float alturaOriginal;
    private Vector3 centroOriginal;
    private bool agotado = false;
    private int estadoAnimacion;

    void Start()
    {
        capsula = GetComponent<CapsuleCollider>();

        alturaOriginal = capsula.height;
        centroOriginal = capsula.center;

        resistencia = Mathf.Clamp(
            resistencia, 0f, resistenciaMaxima
        );

        if (barraResistencia != null)
        {
            barraResistencia.minValue = 0f;
            barraResistencia.maxValue = resistenciaMaxima;
            barraResistencia.value = resistencia;
        }

        ActualizarBarra();
    }

    void Update()
    {
        ActualizarControlZombi();
        Keyboard teclado = Keyboard.current;
        if (teclado == null)
        {
            ActualizarAnimacion(Reposo);
            return;
        }

        // Leer movimiento WASD
        float x = 0f;
        float z = 0f;

        if (teclado.wKey.isPressed) z++;
        if (teclado.sKey.isPressed) z--;
        if (teclado.aKey.isPressed) x--;
        if (teclado.dKey.isPressed) x++;

        Vector3 movimiento =
            new Vector3(x, 0f, z).normalized;

        if (teclado.rKey.wasPressedThisFrame)
            ControlarZombi(null);

        if (ZombiControlado != null)
        {
            MoverZombi(movimiento);
            movimiento = Vector3.zero;
        }

        // Solo correr si te estás moviendo
        bool enMovimiento = movimiento.sqrMagnitude > 0f;
        bool quiereCorrer = enMovimiento &&
            (teclado.leftShiftKey.isPressed || teclado.rightShiftKey.isPressed);

        // Consumir o recuperar resistencia
        if (quiereCorrer && !agotado)
        {
            resistencia -=
                consumoResistencia * Time.deltaTime;
        }
        else
        {
            resistencia +=
                recuperacionResistencia * Time.deltaTime;
        }

        resistencia = Mathf.Clamp(
            resistencia, 0f, resistenciaMaxima
        );

        // Bloquear carrera al agotarse
        if (resistencia <= 0f)
            agotado = true;

        // Volver a permitir correr con 25 de resistencia
        if (agotado && resistencia >= 25f)
            agotado = false;

        bool corriendo = quiereCorrer && !agotado;

        ActualizarAnimacion(corriendo ? Correr : enMovimiento ? Caminar : Reposo);

        float velocidadActual = corriendo
            ? velocidadAcelerada
            : velocidad;

        // Aplicar movimiento
        transform.Translate(
            movimiento * velocidadActual * Time.deltaTime,
            Space.Self
        );

        // Agacharse con Ctrl
        bool agachado =
            teclado.leftCtrlKey.isPressed;

        if (agachado)
        {
            capsula.height = Mathf.Clamp(
                alturaAgachado, 0.1f, alturaOriginal
            );

            capsula.center = new Vector3(
                centroOriginal.x,
                centroOriginal.y -
                    (alturaOriginal - capsula.height) / 2f,
                centroOriginal.z
            );
        }
        else
        {
            capsula.height = alturaOriginal;
            capsula.center = centroOriginal;
        }

        // Actualizar interfaz cada fotograma
        ActualizarBarra();
    }

    public void ControlarZombi(Transform zombi)
    {
        if (animadorZombiControlado != null)
            animadorZombiControlado.applyRootMotion = movimientoRaizZombi;

        ZombiControlado = zombi;
        animadorZombiControlado = zombi != null ? zombi.GetComponentInChildren<Animator>() : null;
        if (animadorZombiControlado != null)
        {
            movimientoRaizZombi = animadorZombiControlado.applyRootMotion;
            animadorZombiControlado.applyRootMotion = false;
        }

        tiempoControlRestante = zombi != null ? DuracionControlZombi : 0f;
        ActualizarVisibilidadPersonaje(zombi != null || DentroVehiculo);
    }

    public void CambiarOcupacionVehiculo(bool dentro)
    {
        DentroVehiculo = dentro;
        ActualizarVisibilidadPersonaje(dentro || ZombiControlado != null);
    }

    private void ActualizarVisibilidadPersonaje(bool ocultar)
    {
        if (!ocultar)
        {
            foreach (SkinnedMeshRenderer malla in mallasOcultasDuranteControl)
            {
                if (malla != null)
                    malla.forceRenderingOff = false;
            }
            mallasOcultasDuranteControl.Clear();
            return;
        }

        foreach (SkinnedMeshRenderer malla in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (malla.forceRenderingOff)
                continue;

            malla.forceRenderingOff = true;
            mallasOcultasDuranteControl.Add(malla);
        }
    }

    private void ActualizarControlZombi()
    {
        if (tiempoControlRestante <= 0f)
            return;

        tiempoControlRestante -= Time.deltaTime;
        if (ZombiControlado == null || tiempoControlRestante <= 0f)
            ControlarZombi(null);
    }

    private void MoverZombi(Vector3 movimiento)
    {
        if (movimiento.sqrMagnitude == 0f)
            return;

        Vector3 direccion = ZombiControlado.TransformDirection(movimiento);
        ZombiControlado.position += direccion * (velocidadZombiControlado * Time.deltaTime);
    }

    private void ActualizarAnimacion(int estado)
    {
        if (animador == null || estadoAnimacion == estado)
            return;

        animador.CrossFadeInFixedTime(estado, 0.12f);
        estadoAnimacion = estado;
    }

    void ActualizarBarra()
    {
        float porcentaje = resistenciaMaxima > 0f
            ? resistencia / resistenciaMaxima
            : 0f;

        if (barraResistencia != null)
        {
            barraResistencia.maxValue = resistenciaMaxima;
            barraResistencia.value = resistencia;
        }

        if (rellenoBarra != null)
        {
            if (porcentaje > 0.75f)
                rellenoBarra.color = Color.green;
            else if (porcentaje > 0.50f)
                rellenoBarra.color = Color.yellow;
            else if (porcentaje > 0.25)
                rellenoBarra.color = Color.orange;
            else
            {
                rellenoBarra.color = Color.red;
            }
            
        }
    }
}
