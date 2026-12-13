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
    [SerializeField] private Transform puertaConductor;
    private Quaternion rotacionPuertaCerrada;
    private bool puertaAbierta;
    private AudioSource audioPuerta;
    private AudioSource radio;
    private GestorEnemigos gestorEnemigos;
    private int pistaRadio;
    private float radioCapsula;
    private float alturaCapsula;
    private bool ocupada;
    private RectTransform avisoRect;
    private Vector2 avisoAnclaMinOriginal;
    private Vector2 avisoAnclaMaxOriginal;
    private Vector2 avisoPosicionOriginal;
    private Transform conductoraZombi;
    private Collider[] collidersConductora;
    private bool[] colisionesIgnoradas;
    private Animator animadorConductora;
    private bool movimientoRaizConductora;
    private Transform ciudadanoConductor;
    private Renderer[] mallasCiudadano;
    private bool[] mallasCiudadanoOcultas;
    private Collider[] colisionadoresCiudadano;
    private bool[] colisionadoresCiudadanoActivos;
    private Vector3 posicionCuerpoDurantePosesion;
    private Quaternion rotacionCuerpoDurantePosesion;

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

    internal Vector3 SiguientePuntoDeAcceso(Vector3 origen)
    {
        BoxCollider chasis = GetComponent<BoxCollider>();
        Vector3 puerta = salida.position;
        if (chasis == null || !SegmentoCruzaChasis(origen, puerta, chasis))
            return puerta;

        Vector3 centro = chasis.center;
        Vector3 semiejes = chasis.size * 0.5f;
        const float margen = 0.85f;
        Vector2[] desvioLocal =
        {
            new(centro.x - semiejes.x - margen, centro.z - semiejes.z - margen),
            new(centro.x - semiejes.x - margen, centro.z + semiejes.z + margen),
            new(centro.x + semiejes.x + margen, centro.z - semiejes.z - margen),
            new(centro.x + semiejes.x + margen, centro.z + semiejes.z + margen),
            new(centro.x - semiejes.x - margen, centro.z),
            new(centro.x + semiejes.x + margen, centro.z),
            new(centro.x, centro.z - semiejes.z - margen),
            new(centro.x, centro.z + semiejes.z + margen)
        };

        var puntos = new Vector3[desvioLocal.Length];
        for (int i = 0; i < desvioLocal.Length; i++)
        {
            puntos[i] = transform.TransformPoint(new Vector3(desvioLocal[i].x, centro.y, desvioLocal[i].y));
            puntos[i].y = puerta.y;
        }

        // Busca una cadena de puntos alrededor de la carrocería. Hace falta más
        // de un giro cuando la zombi llega por el lado opuesto a la puerta.
        int cantidad = puntos.Length;
        var costes = new float[cantidad];
        var anteriores = new int[cantidad];
        var visitados = new bool[cantidad];
        for (int i = 0; i < cantidad; i++)
        {
            costes[i] = SegmentoCruzaChasis(origen, puntos[i], chasis)
                ? float.PositiveInfinity
                : DistanciaHorizontal(origen, puntos[i]);
            anteriores[i] = -1;
        }

        for (int paso = 0; paso < cantidad; paso++)
        {
            int actual = -1;
            float menorCoste = float.PositiveInfinity;
            for (int i = 0; i < cantidad; i++)
                if (!visitados[i] && costes[i] < menorCoste)
                {
                    actual = i;
                    menorCoste = costes[i];
                }

            if (actual < 0)
                break;
            visitados[actual] = true;

            for (int siguiente = 0; siguiente < cantidad; siguiente++)
            {
                if (visitados[siguiente] || actual == siguiente ||
                    SegmentoCruzaChasis(puntos[actual], puntos[siguiente], chasis))
                    continue;

                float coste = costes[actual] + DistanciaHorizontal(puntos[actual], puntos[siguiente]);
                if (coste >= costes[siguiente])
                    continue;

                costes[siguiente] = coste;
                anteriores[siguiente] = actual;
            }
        }

        int ultimo = -1;
        float mejorRecorrido = float.PositiveInfinity;
        for (int i = 0; i < cantidad; i++)
        {
            if (!float.IsPositiveInfinity(costes[i]) && !SegmentoCruzaChasis(puntos[i], puerta, chasis))
            {
                float recorrido = costes[i] + DistanciaHorizontal(puntos[i], puerta);
                if (recorrido < mejorRecorrido)
                {
                    ultimo = i;
                    mejorRecorrido = recorrido;
                }
            }
        }

        if (ultimo < 0)
            return puerta;

        var ruta = new List<int>();
        for (int cursor = ultimo; cursor >= 0; cursor = anteriores[cursor])
            ruta.Add(cursor);
        ruta.Reverse();
        foreach (int indice in ruta)
            if (DistanciaHorizontal(origen, puntos[indice]) > 0.65f)
                return puntos[indice];

        return puerta;
    }

    private static float DistanciaHorizontal(Vector3 a, Vector3 b) =>
        Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    private bool SegmentoCruzaChasis(Vector3 desde, Vector3 hasta, BoxCollider chasis)
    {
        Vector3 a = transform.InverseTransformPoint(desde);
        Vector3 b = transform.InverseTransformPoint(hasta);
        Vector3 centro = chasis.center;
        Vector3 semiejes = chasis.size * 0.5f;
        const float margen = 0.05f;
        float minimoX = centro.x - semiejes.x - margen;
        float maximoX = centro.x + semiejes.x + margen;
        float minimoZ = centro.z - semiejes.z - margen;
        float maximoZ = centro.z + semiejes.z + margen;
        float inicio = 0f;
        float fin = 1f;
        return RecortarSegmento(a.x, b.x - a.x, minimoX, maximoX, ref inicio, ref fin) &&
            RecortarSegmento(a.z, b.z - a.z, minimoZ, maximoZ, ref inicio, ref fin);
    }

    private static bool RecortarSegmento(float inicioEje, float direccion, float minimo, float maximo,
        ref float inicio, ref float fin)
    {
        if (Mathf.Abs(direccion) < 0.0001f)
            return inicioEje >= minimo && inicioEje <= maximo;

        float uno = (minimo - inicioEje) / direccion;
        float dos = (maximo - inicioEje) / direccion;
        if (uno > dos)
            (uno, dos) = (dos, uno);
        inicio = Mathf.Max(inicio, uno);
        fin = Mathf.Min(fin, dos);
        return inicio <= fin;
    }

    internal bool MontarZombi(Transform zombi, PlayerController objetivo)
    {
        if (!Disponible || objetivo == null || (salida.position - zombi.position).sqrMagnitude > 2.2f * 2.2f)
            return false;

        puertaAbierta = false;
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
        puertaAbierta = false;
        vehiculos.Remove(this);
        DesmontarZombi(conductoraZombi);
        if (ocupada)
            ApagarRadio();
        if (vehiculos.Count == 0 && aviso != null)
            aviso.text = "";
    }

    void Start()
    {
        if (puertaConductor != null)
            rotacionPuertaCerrada = puertaConductor.localRotation;
        camioneta = GetComponent<CarController>();
        if (jugador == null)
            jugador = FindAnyObjectByType<PlayerController>();

        if (aviso == null)
            aviso = GameObject.Find("Aviso de Pickup")?.GetComponent<TMP_Text>();

        if (aviso != null)
        {
            avisoRect = aviso.rectTransform;
            avisoAnclaMinOriginal = avisoRect.anchorMin;
            avisoAnclaMaxOriginal = avisoRect.anchorMax;
            avisoPosicionOriginal = avisoRect.anchoredPosition;
        }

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

            if (!vehiculo.Disponible || vehiculo.jugador != jugador || !jugador.isActiveAndEnabled ||
                (jugador.ZombiControlado != null && !jugador.EsCiudadanoControlado))
                continue;

            Transform personaje = jugador.EsCiudadanoControlado && jugador.ZombiControlado != null
                ? jugador.ZombiControlado : jugador.transform;
            float distancia = (personaje.position - vehiculo.asiento.position).sqrMagnitude;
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
            : puertaAbierta ? "G · Montar" : "G · Abrir puerta";
        Keyboard teclado = Keyboard.current;
        if (teclado?.gKey.wasPressedThisFrame == true)
        {
            if (ocupada)
            {
                if (Bajar())
                    mensaje = "G · Abrir puerta";
                else
                {
                    salidaBloqueadaHasta = Time.time + 1.25f;
                    mensaje = "Sin espacio para bajar";
                }
            }
            else if (!puertaAbierta)
            {
                puertaAbierta = true;
                if (audioPuerta != null)
                    audioPuerta.PlayOneShot(sonidoPuerta);
                mensaje = "G · Montar";
            }
            else if (Montar())
            {
                puertaAbierta = false;
                mensaje = "G · Bajar";
            }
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

        if (jugador.EsCiudadanoControlado && jugador.ZombiControlado != null)
        {
            ciudadanoConductor = jugador.ZombiControlado;
            posicionCuerpoDurantePosesion = jugador.transform.position;
            rotacionCuerpoDurantePosesion = jugador.transform.rotation;
            ciudadanoConductor.GetComponent<PeatonCivil>()?.ActualizarMovimientoControlado(false, false, false);
            ciudadanoConductor.GetComponent<DialogosCivil>()?.Presencia(false);
            mallasCiudadano = ciudadanoConductor.GetComponentsInChildren<Renderer>(true);
            mallasCiudadanoOcultas = new bool[mallasCiudadano.Length];
            for (int i = 0; i < mallasCiudadano.Length; i++)
            {
                mallasCiudadanoOcultas[i] = mallasCiudadano[i].forceRenderingOff;
                mallasCiudadano[i].forceRenderingOff = true;
            }
            colisionadoresCiudadano = ciudadanoConductor.GetComponentsInChildren<Collider>(true);
            colisionadoresCiudadanoActivos = new bool[colisionadoresCiudadano.Length];
            for (int i = 0; i < colisionadoresCiudadano.Length; i++)
            {
                colisionadoresCiudadanoActivos[i] = colisionadoresCiudadano[i].enabled;
                colisionadoresCiudadano[i].enabled = false;
            }
        }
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
            arma.MostrarTemporizadorControl(false);
            arma.gameObject.SetActive(false);
        }
        gestorEnemigos?.MostrarContadorPosesion(false);
        jugador.MostrarBarraResistencia(false);
        CambiarPosicionAvisoVehiculo(true);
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
        CambiarPosicionAvisoVehiculo(false);
        Quaternion rotacion = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        bool conduciaCiudadano = ciudadanoConductor != null;
        RestaurarCiudadanoConductor(posicion, rotacion);
        Vector3 posicionJugador = conduciaCiudadano ? posicionCuerpoDurantePosesion : posicion;
        Quaternion rotacionJugador = conduciaCiudadano ? rotacionCuerpoDurantePosesion : rotacion;
        jugador.transform.SetPositionAndRotation(posicionJugador, rotacionJugador);
        cuerpoJugador.position = posicionJugador;
        cuerpoJugador.rotation = rotacionJugador;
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
            arma.MostrarTemporizadorControl(true);
        }
        gestorEnemigos?.MostrarContadorPosesion(true);
        jugador.MostrarBarraResistencia(true);
        if (mira != null)
            mira.enabled = miraActiva;

        if (audioPuerta != null)
            audioPuerta.PlayOneShot(sonidoPuerta);

        return true;
    }

    private void RestaurarCiudadanoConductor(Vector3 posicion, Quaternion rotacion)
    {
        if (ciudadanoConductor == null)
            return;
        ciudadanoConductor.SetPositionAndRotation(posicion, rotacion);
        ciudadanoConductor.GetComponent<DialogosCivil>()?.Presencia(true);
        for (int i = 0; i < mallasCiudadano.Length; i++)
            if (mallasCiudadano[i] != null)
                mallasCiudadano[i].forceRenderingOff = mallasCiudadanoOcultas[i];
        for (int i = 0; i < colisionadoresCiudadano.Length; i++)
            if (colisionadoresCiudadano[i] != null)
                colisionadoresCiudadano[i].enabled = colisionadoresCiudadanoActivos[i];
        // Reinicia la gravedad y el último suelo seguro sin soltar la posesión.
        if (jugador.EsCiudadanoControlado && jugador.ZombiControlado == ciudadanoConductor)
            jugador.ControlarCiudadano(ciudadanoConductor.GetComponent<PeatonCivil>());
        ciudadanoConductor = null;
        mallasCiudadano = null;
        mallasCiudadanoOcultas = null;
        colisionadoresCiudadano = null;
        colisionadoresCiudadanoActivos = null;
    }

    private void CambiarPosicionAvisoVehiculo(bool conduciendo)
    {
        if (avisoRect == null)
            return;

        if (conduciendo)
        {
            avisoRect.anchorMin = avisoRect.anchorMax = new Vector2(0.5f, 0f);
            avisoRect.anchoredPosition = new Vector2(0f, 42f);
        }
        else
        {
            avisoRect.anchorMin = avisoAnclaMinOriginal;
            avisoRect.anchorMax = avisoAnclaMaxOriginal;
            avisoRect.anchoredPosition = avisoPosicionOriginal;
        }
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
        if (puertaConductor != null)
        {
            Quaternion destino = puertaAbierta
                ? rotacionPuertaCerrada * Quaternion.Euler(0f, 65f, 0f)
                : rotacionPuertaCerrada;
            puertaConductor.localRotation = Quaternion.RotateTowards(
                puertaConductor.localRotation, destino, 240f * Time.deltaTime);
        }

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
        if (ciudadanoConductor != null)
            ciudadanoConductor.SetPositionAndRotation(asiento.position, rotacion);
        else
            jugador.transform.SetPositionAndRotation(asiento.position, rotacion);

        Vector3 objetivoCamara = camaraConduccion.position;
        Vector3 haciaCamara = objetivoCamara - asiento.position;
        if (ProyectilEnergia.BuscarImpacto(asiento.position, haciaCamara.normalized, haciaCamara.magnitude,
            transform, jugador.transform, out RaycastHit obstaculo))
            objetivoCamara = asiento.position + haciaCamara.normalized * Mathf.Max(0.3f, obstaculo.distance - 0.15f);

        primeraPersona.camara.SetPositionAndRotation(objetivoCamara, camaraConduccion.rotation);
    }
}
