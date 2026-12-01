using System.Collections.Generic;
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
    [SerializeField] private AudioClip[] pistasRadio;

    private static readonly List<MontajeVehiculo> vehiculos = new List<MontajeVehiculo>();
    private CarController camioneta;
    private CapsuleCollider capsula;
    private PrimeraPersona primeraPersona;
    private ScriptSalto salto;
    private ArmaEnergia arma;
    private Rigidbody cuerpoJugador;
    private AudioSource audioPuerta;
    private AudioSource radio;
    private GestorEnemigos gestorEnemigos;
    private int pistaRadio;
    private float radioCapsula;
    private float alturaCapsula;
    private bool ocupada;
    private Transform conductoraZombi;
    private Collider[] collidersConductora;
    private bool[] colisionesIgnoradas;
    private Animator animadorConductora;
    private bool movimientoRaizConductora;

    private bool Disponible => isActiveAndEnabled && camioneta != null && camioneta.isActiveAndEnabled &&
        asiento != null && salida != null && !ocupada && conductoraZombi == null;

    internal static MontajeVehiculo BuscarCamionetaLibre(Vector3 origen, float alcance)
    {
        MontajeVehiculo cercana = null;
        float distanciaMinima = alcance * alcance;
        foreach (MontajeVehiculo vehiculo in vehiculos)
        {
            if (!vehiculo.Disponible)
                continue;

            float distancia = (vehiculo.salida.position - origen).sqrMagnitude;
            if (distancia < distanciaMinima)
            {
                distanciaMinima = distancia;
                cercana = vehiculo;
            }
        }
        return cercana;
    }

    internal Vector3 AccesoConductora => salida.position;

    internal bool MontarZombi(Transform zombi, PlayerController objetivo)
    {
        if (!Disponible || objetivo == null || (salida.position - zombi.position).sqrMagnitude > 2.2f * 2.2f)
            return false;

        conductoraZombi = zombi;
        animadorConductora = zombi.GetComponentInChildren<Animator>();
        if (animadorConductora != null)
        {
            movimientoRaizConductora = animadorConductora.applyRootMotion;
            animadorConductora.applyRootMotion = false;
        }
        var chasis = GetComponent<BoxCollider>();
        collidersConductora = zombi.GetComponentsInChildren<Collider>();
        colisionesIgnoradas = new bool[collidersConductora.Length];
        for (int i = 0; i < collidersConductora.Length; i++)
        {
            Collider collider = collidersConductora[i];
            colisionesIgnoradas[i] = Physics.GetIgnoreCollision(chasis, collider);
            Physics.IgnoreCollision(chasis, collider);
        }
        PosicionarConductoraZombi();
        camioneta.ConducirContra(zombi, objetivo);
        zombi.GetComponent<VidaZombi>()?.CambiarPerdidaVidaConduciendo(true);
        return true;
    }

    internal void DesmontarZombi(Transform zombi)
    {
        if (!ReferenceEquals(conductoraZombi, zombi) || collidersConductora == null)
            return;

        if (zombi != null)
        {
            zombi.GetComponent<VidaZombi>()?.CambiarPerdidaVidaConduciendo(false);
            if (salida != null)
                zombi.SetPositionAndRotation(salida.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }
        var chasis = GetComponent<BoxCollider>();
        for (int i = 0; i < collidersConductora.Length; i++)
            if (collidersConductora[i] != null)
                Physics.IgnoreCollision(chasis, collidersConductora[i], colisionesIgnoradas[i]);

        if (animadorConductora != null)
            animadorConductora.applyRootMotion = movimientoRaizConductora;
        conductoraZombi = null;
        animadorConductora = null;
        collidersConductora = null;
        colisionesIgnoradas = null;
        if (camioneta != null)
            camioneta.CambiarOcupacion(false);
    }

    private void PosicionarConductoraZombi()
    {
        conductoraZombi.SetPositionAndRotation(asiento.position - transform.up * 0.72f, asiento.rotation);
    }
    private bool saltoActivo;
    private bool armaActiva;
    private bool miraActiva;
    private bool cinematicoOriginal;
    private float salidaBloqueadaHasta;
    private int velocidadMostrada;

    void OnEnable()
    {
        vehiculos.Add(this);
    }

    void OnDisable()
    {
        vehiculos.Remove(this);
        DesmontarZombi(conductoraZombi);
        if (ocupada)
            ApagarRadio();
        if (vehiculos.Count == 0 && aviso != null)
            aviso.text = "";
    }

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
        gestorEnemigos = jugador.GetComponent<GestorEnemigos>();

        if (pistasRadio != null && pistasRadio.Length > 0 && pistasRadio[0] != null)
        {
            radio = gameObject.AddComponent<AudioSource>();
            radio.playOnAwake = false;
            radio.loop = true;
            radio.spatialBlend = 0f;
            radio.volume = 0.35f;
        }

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
        if (Time.timeScale == 0f || vehiculos[0] != this)
            return;

        MontajeVehiculo vehiculo = SeleccionarVehiculo();
        string mensaje = vehiculo != null ? vehiculo.GestionarInteraccion() : "";
        if (aviso != null && aviso.text != mensaje)
            aviso.text = mensaje;
    }

    private MontajeVehiculo SeleccionarVehiculo()
    {
        MontajeVehiculo cercano = null;
        float mejorDistancia = float.PositiveInfinity;
        foreach (MontajeVehiculo vehiculo in vehiculos)
        {
            if (vehiculo.ocupada)
                return vehiculo;

            if (!vehiculo.Disponible || vehiculo.jugador != jugador || !jugador.isActiveAndEnabled || jugador.ZombiControlado != null)
                continue;

            float distancia = (jugador.transform.position - vehiculo.asiento.position).sqrMagnitude;
            if (distancia <= vehiculo.distanciaMontaje * vehiculo.distanciaMontaje && distancia < mejorDistancia)
            {
                cercano = vehiculo;
                mejorDistancia = distancia;
            }
        }

        return cercano;
    }

    private string GestionarInteraccion()
    {
        string mensaje = ocupada
            ? Time.time < salidaBloqueadaHasta ? "Sin espacio para bajar" : "G · Bajar"
            : "G · Montar";
        Keyboard teclado = Keyboard.current;
        if (teclado?.gKey.wasPressedThisFrame == true)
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
        else if (ocupada && radio != null && teclado?.rKey.wasPressedThisFrame == true)
        {
            pistaRadio = (pistaRadio + 1) % pistasRadio.Length;
            ReproducirRadio();
        }

        if (ocupada && radio != null && radio.clip != null)
            mensaje += $"\nR · Cambiar radio · {radio.clip.name}";

        return mensaje;
    }

    private void ReproducirRadio()
    {
        if (radio == null)
            return;

        radio.clip = pistasRadio[pistaRadio];
        radio.Play();
        gestorEnemigos?.CambiarRadioVehiculo(true);
    }

    private void ApagarRadio()
    {
        if (radio == null)
            return;

        radio.Stop();
        gestorEnemigos?.CambiarRadioVehiculo(false);
    }

    bool Montar()
    {
        if (!Disponible)
            return false;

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
            arma.MostrarContadorBalas(false);
            arma.gameObject.SetActive(false);
        }
        gestorEnemigos?.MostrarContadorPosesion(false);
        if (mira != null)
        {
            miraActiva = mira.enabled;
            mira.enabled = false;
        }

        camioneta.CambiarOcupacion(true, gestorEnemigos);
        ReproducirRadio();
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
        ApagarRadio();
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
        {
            arma.gameObject.SetActive(armaActiva);
            arma.MostrarContadorBalas(true);
        }
        gestorEnemigos?.MostrarContadorPosesion(true);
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
        if (conductoraZombi != null)
            PosicionarConductoraZombi();
        else if (collidersConductora != null)
            DesmontarZombi(conductoraZombi);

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
