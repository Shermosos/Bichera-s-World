using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CarController))]
public class MontajeVehiculo : MonoBehaviour
{
    [SerializeField] private Transform asiento;
    [SerializeField] private Transform salida;
    [SerializeField] private Transform camaraConduccion;
    [SerializeField] private PlayerController jugador;
    [SerializeField] private TMP_Text aviso;
    [SerializeField] private TMP_Text velocimetro;
    [SerializeField] private TMP_Text mira;
    [SerializeField, Min(0.5f)] private float distanciaMontaje = 3.2f;
    [SerializeField] private AudioClip sonidoPuerta;

    private CarController camioneta;
    private CapsuleCollider capsula;
    private PrimeraPersona primeraPersona;
    private ScriptSalto salto;
    private ArmaEnergia arma;
    private Rigidbody cuerpoJugador;
    private AudioSource audioPuerta;
    private float radioCapsula;
    private float alturaCapsula;
    private bool ocupada;
    private bool saltoActivo;
    private bool armaActiva;
    private bool miraActiva;
    private bool cinematicoOriginal;
    private float salidaBloqueadaHasta;
    private int velocidadMostrada;

    void Start()
    {
        camioneta = GetComponent<CarController>();
        if (jugador == null)
            jugador = FindAnyObjectByType<PlayerController>();

        if (aviso == null)
            aviso = GameObject.Find("Aviso de Pickup")?.GetComponent<TMP_Text>();

        if (!camioneta.enabled || jugador == null || asiento == null || salida == null || camaraConduccion == null)
        {
            enabled = false;
            return;
        }

        capsula = jugador.GetComponent<CapsuleCollider>();
        primeraPersona = jugador.GetComponent<PrimeraPersona>();
        salto = jugador.GetComponent<ScriptSalto>();
        arma = jugador.GetComponentInChildren<ArmaEnergia>(true);
        if (capsula == null || primeraPersona == null || primeraPersona.camara == null)
        {
            enabled = false;
            return;
        }

        radioCapsula = capsula.radius;
        alturaCapsula = capsula.height;

        if (sonidoPuerta != null)
        {
            audioPuerta = salida.gameObject.AddComponent<AudioSource>();
            audioPuerta.playOnAwake = false;
            audioPuerta.spatialBlend = 1f;
            audioPuerta.minDistance = 5f;
            audioPuerta.maxDistance = 20f;
        }
    }

    void Update()
    {
        if (Time.timeScale == 0f)
            return;

        bool cerca = jugador.isActiveAndEnabled && jugador.ZombiControlado == null &&
            (jugador.transform.position - asiento.position).sqrMagnitude <= distanciaMontaje * distanciaMontaje;
        string mensaje = ocupada
            ? Time.time < salidaBloqueadaHasta ? "Sin espacio para bajar" : "G · Bajar"
            : cerca ? "G · Montar" : "";
        if ((ocupada || cerca) && Keyboard.current?.gKey.wasPressedThisFrame == true)
        {
            if (ocupada)
            {
                if (Bajar())
                    mensaje = "G · Montar";
                else
                {
                    salidaBloqueadaHasta = Time.time + 1.25f;
                    mensaje = "Sin espacio para bajar";
                }
            }
            else if (Montar())
                mensaje = "G · Bajar";
        }

        if (aviso != null && aviso.text != mensaje)
            aviso.text = mensaje;
    }

    bool Montar()
    {
        cuerpoJugador = jugador.GetComponent<Rigidbody>();
        if (cuerpoJugador == null)
            return false;

        ocupada = true;
        salidaBloqueadaHasta = 0f;
        cinematicoOriginal = cuerpoJugador.isKinematic;
        if (!cinematicoOriginal)
        {
            cuerpoJugador.linearVelocity = Vector3.zero;
            cuerpoJugador.angularVelocity = Vector3.zero;
        }
        cuerpoJugador.isKinematic = true;
        capsula.enabled = false;
        jugador.CambiarOcupacionVehiculo(true);
        jugador.enabled = false;
        primeraPersona.enabled = false;

        if (salto != null)
        {
            saltoActivo = salto.enabled;
            salto.enabled = false;
        }
        if (arma != null)
        {
            armaActiva = arma.gameObject.activeSelf;
            arma.gameObject.SetActive(false);
        }
        if (mira != null)
        {
            miraActiva = mira.enabled;
            mira.enabled = false;
        }

        camioneta.CambiarOcupacion(true, jugador.GetComponent<GestorEnemigos>());
        if (velocimetro != null)
        {
            velocidadMostrada = -1;
            velocimetro.enabled = true;
            ActualizarVelocimetro();
        }
        ActualizarPosicionConductor();
        return true;
    }

    bool Bajar()
    {
        Vector3 ladoOpuesto = transform.position + transform.right * 2.3f;
        Vector3 detras = transform.position - transform.forward * 3.5f;
        if (!BuscarSalida(salida.position, out Vector3 posicion) &&
            !BuscarSalida(ladoOpuesto, out posicion) &&
            !BuscarSalida(detras, out posicion))
            return false;

        ocupada = false;
        camioneta.CambiarOcupacion(false);
        if (velocimetro != null)
            velocimetro.enabled = false;
        Quaternion rotacion = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        jugador.transform.SetPositionAndRotation(posicion, rotacion);
        cuerpoJugador.position = posicion;
        cuerpoJugador.rotation = rotacion;
        cuerpoJugador.isKinematic = cinematicoOriginal;
        capsula.enabled = true;
        jugador.CambiarOcupacionVehiculo(false);
        jugador.enabled = true;
        primeraPersona.enabled = true;

        if (salto != null)
            salto.enabled = saltoActivo;
        if (arma != null)
            arma.gameObject.SetActive(armaActiva);
        if (mira != null)
            mira.enabled = miraActiva;

        if (audioPuerta != null)
            audioPuerta.PlayOneShot(sonidoPuerta);

        return true;
    }

    bool BuscarSalida(Vector3 punto, out Vector3 posicion)
    {
        posicion = default;
        if (!Physics.Raycast(punto + Vector3.up * 2.5f, Vector3.down, out RaycastHit suelo,
            5f, ~0, QueryTriggerInteraction.Ignore) || suelo.normal.y < 0.6f ||
            suelo.collider.transform.IsChildOf(transform))
            return false;

        posicion = suelo.point + Vector3.up * 0.08f;
        Vector3 baseCapsula = posicion + Vector3.up * radioCapsula;
        Vector3 cabeza = posicion + Vector3.up * (alturaCapsula - radioCapsula);
        return !Physics.CheckCapsule(baseCapsula, cabeza, radioCapsula, ~0, QueryTriggerInteraction.Ignore);
    }

    void LateUpdate()
    {
        if (!ocupada)
            return;

        ActualizarPosicionConductor();
        if (velocimetro != null)
            ActualizarVelocimetro();
    }

    void ActualizarVelocimetro()
    {
        int velocidad = Mathf.RoundToInt(camioneta.VelocidadKmh);
        if (velocidad == velocidadMostrada)
            return;

        velocidadMostrada = velocidad;
        velocimetro.SetText("{0:0} km/h", velocidad);
    }

    void ActualizarPosicionConductor()
    {
        Quaternion rotacion = Quaternion.Euler(0f, asiento.eulerAngles.y, 0f);
        jugador.transform.SetPositionAndRotation(asiento.position, rotacion);

        Vector3 objetivoCamara = camaraConduccion.position;
        Vector3 haciaCamara = objetivoCamara - asiento.position;
        if (ProyectilEnergia.BuscarImpacto(asiento.position, haciaCamara.normalized, haciaCamara.magnitude,
            transform, jugador.transform, out RaycastHit obstaculo))
            objetivoCamara = asiento.position + haciaCamara.normalized * Mathf.Max(0.3f, obstaculo.distance - 0.15f);

        primeraPersona.camara.SetPositionAndRotation(objetivoCamara, camaraConduccion.rotation);
    }
}
