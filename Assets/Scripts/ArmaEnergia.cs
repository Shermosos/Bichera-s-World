using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

[DefaultExecutionOrder(10)]
public class ArmaEnergia : MonoBehaviour
{
    [System.Serializable]
    public class AjustesPrecision
    {
        [Tooltip("Ángulos en grados. Valores iniciales equilibrados para un rifle de asalto.")]
        public float dispersionQuieto = 0.08f;
        public float dispersionAndando = 0.22f;
        public float dispersionCorriendo = 0.38f;
        public float dispersionEnAire = 0.55f;
        [Range(0.1f, 1f)] public float multiplicadorAgachado = 0.65f;
        public float dispersionPorDisparo = 0.06f;
        public float dispersionMaxima = 0.75f;
        public float recuperacionPorSegundo = 3.5f;
        [Tooltip("Multiplica solo el desvío horizontal aleatorio para que las balas se abran más a los lados.")]
        [Min(1f)] public float multiplicadorLateral = 1.1f;
        [Tooltip("Desplazamiento horizontal/vertical en grados por bala. Al terminar la lista, se repite el último valor.")]
        public Vector2[] patronRetroceso =
        {
            new Vector2(0f, 0.15f), new Vector2(0.08f, 0.2f), new Vector2(0.14f, 0.23f),
            new Vector2(0.22f, 0.25f), new Vector2(0.3f, 0.27f), new Vector2(0.38f, 0.28f),
            new Vector2(0.45f, 0.3f), new Vector2(0.52f, 0.31f), new Vector2(0.6f, 0.32f)
        };
    }

    [Header("Referencias")]
    public Camera cam;
    public Transform puntoDisparo;            // Opcional: punta del cañón

    [Header("Posición en pantalla (relativa a la cámara)")]
    public Vector3 posicion = new Vector3(0.3f, -0.4f, 0.8f);
    public Vector3 rotacion = Vector3.zero;   // Prueba Y = 90 o -90 si apunta de lado
    public float escala = 1f;

    [SerializeField] private AgarreRifle agarre;
    private Animator avatarAgarreCiudadano;
    private AgarreRifle agarreCiudadano;

    [Header("Disparo")]
    public float cadencia = 0.15f;            // Segundos entre disparos
    public float velocidadProyectil = 60f;
    public float alcance = 100f;
    public Color colorEnergia = new Color(0.15f, 1f, 0.25f, 1f);
    [SerializeField] private Color colorControl = Color.yellow;
    public GameObject proyectilPrefab;        // Opcional: si lo dejas vacío se crea uno de energía

    [Header("Precisión y retroceso")]
    [SerializeField] private AjustesPrecision precision = new AjustesPrecision();
        [SerializeField, Tooltip("Arrastra las cuatro piezas de la mira (arriba, derecha, abajo, izquierda).")]
        private RectTransform[] piezasMira;
    [SerializeField, Min(0f)] private float aperturaMiraMaxima = 28f;
    [SerializeField, Tooltip("Inclina visualmente el arma hacia arriba con el retroceso.")] private bool mostrarRetrocesoEnArma = true;
    [SerializeField, Min(0f)] private float retrocesoVisual = 0.8f;

    [Header("Munición")]
    private const int CapacidadCargador = 30;
    private const int CapacidadReserva = 20;
    [SerializeField, Min(0.1f)] private float duracionRecarga = 0.9f;
    [SerializeField] private TMP_Text contadorBalas;
    [SerializeField] private TMP_Text avisoCajaMunicion;
    [SerializeField] private TMP_Text temporizadorControl;

    [Header("Sonidos")]
    [SerializeField] private AudioClip sonidoRecarga;
    [SerializeField] private AudioClip sonidoDisparo;
    [FormerlySerializedAs("sonidoPosesion")]
    [SerializeField] private AudioClip sonidoEnergia;
    [SerializeField] private AudioClip sonidoMagiaZombi;

    Transform jugador;
    private AudioSource audioArma;
    private PlayerController controlador;
    private GestorEnemigos gestorRondas;
    private Renderer[] renderizadoresArma;
    private bool rifleOculto;
    private bool hombroIzquierdo;
    float siguienteDisparo;
    private int balas;
    private int reserva;
    private int segundosControlMostrados;
    private float tiempoRecargaRestante;
    private Vector3 desplazamientoRecarga;
    private float instanteRetroceso = float.NegativeInfinity;
    private Quaternion giroRecarga = Quaternion.identity;
    private float dispersionRafaga;
    private int disparosRafaga;
    private float ultimaHoraDisparo = -100f;
    private float dispersionActual;
    private Rigidbody cuerpoJugador;
    private Vector3 posicionAnteriorJugador;
    private Vector2[] posicionesMiraIniciales;
    static Material matEnergia;

    internal static Material MaterialEnergia
    {
        get
        {
            if (matEnergia == null)
                matEnergia = new Material(Shader.Find("Sprites/Default"));
            return matEnergia;
        }
    }

    void Awake()
    {
        jugador = transform.root;             // El jugador (Capsule) antes de mover el arma
        controlador = jugador.GetComponent<PlayerController>();
        cuerpoJugador = jugador.GetComponent<Rigidbody>();
        gestorRondas = jugador.GetComponent<GestorEnemigos>();
        renderizadoresArma = GetComponentsInChildren<Renderer>(true);
        agarre?.Inicializar(jugador.GetComponent<Animator>());

        if ((sonidoRecarga != null || sonidoDisparo != null) && !TryGetComponent(out audioArma))
        {
            audioArma = gameObject.AddComponent<AudioSource>();
            audioArma.playOnAwake = false;
            audioArma.spatialBlend = 0f;
        }
    }

    void Start()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) { Debug.LogError("ArmaEnergia: no hay cámara."); enabled = false; return; }

        // Que no se corte el arma al acercarla a la cámara
        cam.nearClipPlane = 0.01f;

        // Sin colliders en el arma: no empuja al jugador ni tapa los disparos
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        transform.SetParent(cam.transform, false);
        transform.localScale = Vector3.one * escala;
        transform.SetLocalPositionAndRotation(posicion, Quaternion.Euler(rotacion));

        balas = CapacidadCargador;
        reserva = CapacidadReserva;
        posicionAnteriorJugador = jugador.position;
        if (piezasMira != null)
        {
            posicionesMiraIniciales = new Vector2[piezasMira.Length];
            for (int i = 0; i < piezasMira.Length; i++)
                if (piezasMira[i] != null)
                    posicionesMiraIniciales[i] = piezasMira[i].anchoredPosition;
        }
        ActualizarContador();
    }

    void LateUpdate()
    {
        if (controlador != null && controlador.Muerto)
        {
            ActualizarAvatarAgarre(null);
            return;
        }

        ActualizarPrecisionYRetroceso();

        Transform zombi = controlador != null ? controlador.ZombiControlado : null;
        bool ciudadanoControlado = controlador != null && controlador.EsCiudadanoControlado;
        ActualizarAvatarAgarre(controlador != null ? controlador.AnimadorCiudadano : null);
        CambiarVisibilidadRifle(zombi != null && !ciudadanoControlado);
        Mouse raton = Mouse.current;

        int segundos = controlador != null ? controlador.SegundosControlRestantes : 0;
        if (temporizadorControl != null)
        {
            segundosControlMostrados = segundos;
            if (ciudadanoControlado)
            {
                temporizadorControl.enabled = true;
                temporizadorControl.text = "Control del ciudadano: indefinido · R para salir";
            }
            else
            {
                temporizadorControl.enabled = segundos > 0;
                if (segundos > 0)
                    temporizadorControl.text = $"Control del zombi: {segundos} s";
            }
        }

        CajaMunicion cajaCercana = zombi == null && Time.timeScale > 0f &&
            controlador != null && !controlador.DentroVehiculo
            ? CajaMunicion.BuscarCercana(controlador.transform.position)
            : null;
        MostrarAvisoCaja(cajaCercana != null);

        if (zombi != null && !ciudadanoControlado)
        {
            if (tiempoRecargaRestante > 0f)
                ActualizarRecarga();

            if (raton != null && raton.leftButton.isPressed && Time.time >= siguienteDisparo)
            {
                siguienteDisparo = Time.time + cadencia;
                Disparar(control: false, zombi: zombi);
            }
            return;
        }

        Keyboard teclado = Keyboard.current;
        if (Time.timeScale > 0f && teclado?.qKey.wasPressedThisFrame == true &&
            (controlador == null || !controlador.DentroVehiculo))
            hombroIzquierdo = !hombroIzquierdo;

        if (cajaCercana != null && teclado?.eKey.wasPressedThisFrame == true)
        {
            cajaCercana.Abrir();
            ReponerMunicion();
            ActualizarPoseRifle();
            MostrarAvisoCaja(false);
            return;
        }

        bool recargando = tiempoRecargaRestante > 0f;
        if (recargando)
            ActualizarRecarga();
        ActualizarPoseRifle();

        bool disparoPosesion = raton != null && raton.rightButton.wasPressedThisFrame &&
            gestorRondas != null && gestorRondas.IntentarGastarBalaPosesion();
        if (disparoPosesion)
            Disparar(control: true);

        if (recargando)
            return;

        if (Time.timeScale > 0f && balas < CapacidadCargador && reserva > 0 && teclado != null &&
            (teclado.tKey.wasPressedThisFrame || teclado.uKey.wasPressedThisFrame))
        {
            IniciarRecarga();
            return;
        }

        if (!disparoPosesion && balas > 0 && raton != null &&
            raton.leftButton.isPressed && Time.time >= siguienteDisparo)
        {
            siguienteDisparo = Time.time + cadencia;
            Disparar(control: false);
            balas--;
            if (balas == 0 && reserva > 0)
                IniciarRecarga();
            else
                ActualizarContador();
        }
    }

    private void IniciarRecarga()
    {
        if (tiempoRecargaRestante > 0f || balas >= CapacidadCargador || reserva <= 0)
            return;

        tiempoRecargaRestante = duracionRecarga;
        ReproducirSonido(sonidoRecarga);
        ActualizarContador();
    }

    private void ReponerMunicion()
    {
        balas = CapacidadCargador;
        reserva = CapacidadReserva;
        tiempoRecargaRestante = 0f;
        gestorRondas?.ReponerBalaPosesion();
        controlador?.RestaurarVidaCompleta();
        RestaurarPosicionTrasRecarga();
        ActualizarContador();
    }

    private void MostrarAvisoCaja(bool visible)
    {
        if (avisoCajaMunicion != null && avisoCajaMunicion.enabled != visible)
            avisoCajaMunicion.enabled = visible;
    }

    private void OnDisable()
    {
        ActualizarAvatarAgarre(null);
        MostrarAvisoCaja(false);
    }

    private void ActualizarAvatarAgarre(Animator avatar)
    {
        if (ReferenceEquals(avatar, avatarAgarreCiudadano))
            return;

        agarreCiudadano?.Soltar();
        avatarAgarreCiudadano = avatar;
        agarreCiudadano = avatar != null ? agarre?.ParaAvatar(avatar) : null;
        if (avatar != null)
            agarre?.Soltar();
    }

    private void ReproducirSonido(AudioClip sonido)
    {
        if (audioArma != null && sonido != null)
            audioArma.PlayOneShot(sonido);
    }

    private void CambiarVisibilidadRifle(bool ocultar)
    {
        if (rifleOculto == ocultar)
            return;

        rifleOculto = ocultar;
        foreach (Renderer renderizador in renderizadoresArma)
            renderizador.forceRenderingOff = ocultar;
    }

    private void ActualizarRecarga()
    {
        tiempoRecargaRestante = Mathf.Max(0f, tiempoRecargaRestante - Time.deltaTime);
        if (tiempoRecargaRestante == 0f)
        {
            RestaurarPosicionTrasRecarga();
            int transferidas = Mathf.Min(CapacidadCargador - balas, reserva);
            balas += transferidas;
            reserva -= transferidas;
            ActualizarContador();
            return;
        }

        float movimiento = Mathf.Sin(Mathf.PI * tiempoRecargaRestante / duracionRecarga);
        desplazamientoRecarga = new Vector3(0.025f, -0.09f, -0.06f) * movimiento;
        giroRecarga = Quaternion.Euler(new Vector3(18f, -10f, 12f) * movimiento);
    }

    private void RestaurarPosicionTrasRecarga()
    {
        desplazamientoRecarga = Vector3.zero;
        giroRecarga = Quaternion.identity;
    }

    private void ActualizarPoseRifle()
    {
        if (rifleOculto)
            return;

        float pulso = mostrarRetrocesoEnArma
            ? Mathf.Clamp01(1f - (Time.time - instanteRetroceso) / 0.13f)
            : 0f;
        float intensidad = pulso * pulso * retrocesoVisual;
        Vector3 desplazamiento = desplazamientoRecarga + Vector3.back * (0.025f * intensidad);
        Quaternion giro = Quaternion.AngleAxis(-intensidad, Vector3.right) * Quaternion.Euler(rotacion) * giroRecarga;
        Vector3 escalaRifle = Vector3.one * escala;
        if (hombroIzquierdo)
        {
            escalaRifle.x = -escalaRifle.x;
            giro = AgarreRifle.ReflejarGiro(giro);
        }

        AgarreRifle agarreActual = controlador != null && controlador.EsCiudadanoControlado ? agarreCiudadano : agarre;
        if (controlador != null && !controlador.DentroVehiculo && agarreActual != null && agarreActual.Disponible)
        {
            if (controlador.EsCiudadanoControlado)
                escalaRifle *= agarreActual.EscalaAvatar / cam.transform.lossyScale.x;
            transform.localScale = escalaRifle;
            agarreActual.Colocar(transform, cam.transform, desplazamiento, giro, controlador.Corriendo, hombroIzquierdo);
            return;
        }

        Vector3 posicionLocal = posicion + desplazamiento;
        if (hombroIzquierdo)
            posicionLocal.x = -posicionLocal.x;
        transform.localScale = escalaRifle;
        transform.SetLocalPositionAndRotation(posicionLocal, giro);
    }

    private void ActualizarContador()
    {
        if (contadorBalas == null)
            return;

        string cargador = tiempoRecargaRestante > 0f ? "Recargando" : $"Balas {balas}/{CapacidadCargador}";
        if (balas <= 5 && tiempoRecargaRestante <= 0f)
            cargador = $"<color=#FFA040>{cargador}</color>";
        string aviso = tiempoRecargaRestante <= 0f && balas < CapacidadCargador && reserva > 0
            ? "  ·  [T] Recargar" : "";
        contadorBalas.text = $"{cargador}  ·  Reserva {reserva}/{CapacidadReserva}{aviso}";
    }

    public void MostrarContadorBalas(bool visible)
    {
        if (contadorBalas != null)
            contadorBalas.enabled = visible;
    }

    internal void MostrarTemporizadorControl(bool visible)
    {
        if (temporizadorControl == null)
            return;

        segundosControlMostrados = controlador != null ? controlador.SegundosControlRestantes : 0;
        bool ciudadano = controlador != null && controlador.EsCiudadanoControlado;
        temporizadorControl.enabled = visible && (ciudadano || segundosControlMostrados > 0);
        if (ciudadano)
            temporizadorControl.text = "Control del ciudadano: indefinido · R para salir";
        else if (temporizadorControl.enabled)
            temporizadorControl.text = $"Control del zombi: {segundosControlMostrados} s";
    }

    void Disparar(bool control, Transform zombi = null)
    {
        Color color = zombi != null ? Color.black : control ? colorControl : colorEnergia;
        Vector3 origen = cam.transform.position;
        Vector3 dir = cam.transform.forward;
        if (!control)
        {
            // Cada bala obtiene un pequeño desvío aleatorio dentro del cono calculado.
            if (Time.time - ultimaHoraDisparo > Mathf.Max(cadencia * 2.2f, 0.22f))
                disparosRafaga = 0;
            Vector2 patron = ObtenerDesplazamientoAcumulado(disparosRafaga);
            Vector2 ruido = Random.insideUnitCircle * dispersionActual;
            ruido.x *= precision.multiplicadorLateral;
            Vector2 desvio = Vector2.ClampMagnitude(ruido + patron * 0.15f, 1f);
            Quaternion desviacion = Quaternion.Euler(-desvio.y, desvio.x, 0f);
            dir = cam.transform.rotation * desviacion * Vector3.forward;

            origen = zombi != null
                ? origen + dir * 0.15f
                : puntoDisparo != null ? puntoDisparo.position : transform.position + dir * 0.6f;

            Vector3 objetivo = cam.transform.position + dir * alcance;
            if (ProyectilEnergia.BuscarImpacto(cam.transform.position, dir, alcance,
                jugador, zombi, out RaycastHit impacto, true))
                objetivo = impacto.point;
            dir = (objetivo - origen).normalized;
        }

        GameObject p = !control && zombi == null && proyectilPrefab != null
            ? Instantiate(proyectilPrefab, origen, Quaternion.LookRotation(dir))
            : CrearProyectil(origen, color);
        ProyectilEnergia pe = p.AddComponent<ProyectilEnergia>();
        int rondaPosesion = control ? gestorRondas.RondaActual : -1;
        AudioClip sonidoVuelo = zombi != null ? sonidoMagiaZombi : sonidoEnergia;
        // Los dos clips tienen una entrada silenciosa o muy baja.
        float inicioSonido = zombi != null ? 0.04f : 0.15f;
        pe.Iniciar(dir, velocidadProyectil, alcance, color, jugador, rondaPosesion, zombi, sonidoVuelo, inicioSonido);
        if (!control)
        {
            dispersionRafaga = Mathf.Min(precision.dispersionMaxima, dispersionRafaga + precision.dispersionPorDisparo);
            disparosRafaga++;
            ultimaHoraDisparo = Time.time;
        }
        if (zombi == null)
        {
            instanteRetroceso = Time.time;
            ReproducirSonido(sonidoDisparo);
        }

        // Fogonazo
        GameObject flash = new GameObject("Fogonazo");
        flash.transform.position = origen;
        Light l = flash.AddComponent<Light>();
        l.color = color; l.intensity = 4f; l.range = 6f;
        Destroy(flash, 0.05f);
    }

    // Estima el movimiento horizontal y usa un raycast para detectar si el jugador está en el aire.
    private void ActualizarPrecisionYRetroceso()
    {
        float delta = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 velocidad = (jugador.position - posicionAnteriorJugador) / delta;
        posicionAnteriorJugador = jugador.position;
        if (cuerpoJugador != null && cuerpoJugador.linearVelocity.sqrMagnitude > velocidad.sqrMagnitude)
            velocidad = cuerpoJugador.linearVelocity;
        float rapidez = new Vector2(velocidad.x, velocidad.z).magnitude;
        // El raycast detecta también el ápice del salto, cuando la velocidad vertical es casi cero.
        float distanciaSuelo = 1.15f;
        CapsuleCollider capsula = jugador.GetComponent<CapsuleCollider>();
        if (capsula != null)
            distanciaSuelo = capsula.bounds.extents.y + 0.12f;
        bool enAire = !Physics.Raycast(jugador.position + Vector3.up * 0.08f,
            Vector3.down, distanciaSuelo, ~0, QueryTriggerInteraction.Ignore);
        bool agachado = Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed;

        float dispersionMovimiento = rapidez < 0.15f ? precision.dispersionQuieto :
            rapidez >= (controlador != null ? controlador.velocidadAcelerada * 0.75f : 7f)
                ? precision.dispersionCorriendo : precision.dispersionAndando;
        if (enAire) dispersionMovimiento = precision.dispersionEnAire;
        if (agachado) dispersionMovimiento *= precision.multiplicadorAgachado;

        dispersionRafaga = Mathf.MoveTowards(dispersionRafaga, 0f, precision.recuperacionPorSegundo * Time.deltaTime);
        dispersionActual = Mathf.Min(precision.dispersionMaxima, dispersionMovimiento + dispersionRafaga);
        if (piezasMira != null && posicionesMiraIniciales != null)
        {
            float t = precision.dispersionMaxima > 0f ? Mathf.Clamp01(dispersionActual / (precision.dispersionMaxima + precision.dispersionEnAire)) : 0f;
            Vector2[] direcciones = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
            for (int i = 0; i < piezasMira.Length && i < direcciones.Length; i++)
                if (piezasMira[i] != null)
                    piezasMira[i].anchoredPosition = posicionesMiraIniciales[i] + direcciones[i] * aperturaMiraMaxima * t;
        }

    }

    // Los valores del patrón son desplazamientos incrementales y se acumulan durante la ráfaga.
    private Vector2 ObtenerDesplazamientoAcumulado(int indice)
    {
        if (precision.patronRetroceso == null || precision.patronRetroceso.Length == 0)
            return Vector2.zero;
        Vector2 acumulado = Vector2.zero;
        for (int i = 0; i <= indice; i++)
            acumulado += precision.patronRetroceso[Mathf.Min(i, precision.patronRetroceso.Length - 1)];
        return acumulado;
    }

    GameObject CrearProyectil(Vector3 pos, Color color)
    {
        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        p.name = "ProyectilEnergia";
        Collider colliderProyectil = p.GetComponent<Collider>();
        colliderProyectil.enabled = false;
        Destroy(colliderProyectil);
        p.transform.position = pos;
        p.transform.localScale = Vector3.one * 0.25f;
        MeshRenderer esfera = p.GetComponent<MeshRenderer>();
        esfera.sharedMaterial = MaterialEnergia;
        esfera.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        MaterialPropertyBlock propiedades = new MaterialPropertyBlock();
        propiedades.SetColor("_Color", color);
        esfera.SetPropertyBlock(propiedades);

        TrailRenderer tr = p.AddComponent<TrailRenderer>();
        tr.time = 0.25f;
        tr.widthMultiplier = 0.2f;
        tr.sharedMaterial = MaterialEnergia;
        tr.startColor = color;
        tr.endColor = new Color(color.r, color.g, color.b, 0f);

        Light luz = p.AddComponent<Light>();
        luz.color = color; luz.range = 5f; luz.intensity = 3f;
        return p;
    }
}

// Lógica del proyectil (se añade solo por código, no hace falta ponerlo a mano)
public class ProyectilEnergia : MonoBehaviour
{
    private static readonly RaycastHit[] impactos = new RaycastHit[32];
    Vector3 dir;
    float velocidad, alcance, recorrido;
    Color color;
    Transform ignorar;
    Transform zombiEmisor;
    int rondaPosesion;
    private AudioSource audioVuelo;

    public void Iniciar(Vector3 d, float v, float a, Color c, Transform ign, int ronda,
        Transform zombi, AudioClip sonidoVuelo, float inicioSonido)
    {
        dir = d; velocidad = v; alcance = a; color = c; ignorar = ign;
        rondaPosesion = ronda;
        zombiEmisor = zombi;

        if (sonidoVuelo != null)
        {
            audioVuelo = gameObject.AddComponent<AudioSource>();
            audioVuelo.playOnAwake = false;
            audioVuelo.spatialBlend = 0f;
            audioVuelo.loop = true;
            audioVuelo.clip = sonidoVuelo;
            audioVuelo.timeSamples = Mathf.Min(Mathf.RoundToInt(sonidoVuelo.frequency * inicioSonido),
                sonidoVuelo.samples - 1);
            audioVuelo.Play();
        }
    }

    void Update()
    {
        float paso = velocidad * Time.deltaTime;
        if (paso <= 0f)
            return;

        if (BuscarImpacto(transform.position, dir, paso + 0.1f, ignorar, zombiEmisor,
            out RaycastHit impacto, true, true))
        {
            Impacto(impacto);
            return;
        }

        transform.position += dir * paso;
        recorrido += paso;
        if (recorrido >= alcance)
            Finalizar();
    }

    internal static bool BuscarImpacto(Vector3 origen, Vector3 direccion, float distancia,
        Transform jugador, Transform zombi, out RaycastHit impacto, bool incluirNeumaticos = false,
        bool incluirPeatones = false)
    {
        RaycastHit[] resultados = impactos;
        int cantidad = Physics.RaycastNonAlloc(origen, direccion, resultados, distancia,
            ~0, incluirNeumaticos ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
        if (cantidad == resultados.Length)
        {
            resultados = Physics.RaycastAll(origen, direccion, distancia, ~0,
                incluirNeumaticos ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
            cantidad = resultados.Length;
        }

        impacto = default;
        float distanciaMenor = float.PositiveInfinity;
        for (int i = 0; i < cantidad; i++)
        {
            RaycastHit candidato = resultados[i];
            if (candidato.distance >= distanciaMenor)
                continue;

            Transform objeto = candidato.collider.transform;
            if (candidato.collider.isTrigger &&
                (!incluirNeumaticos || (!CarController.EsZonaImpactoNeumatico(candidato.collider) &&
                    !candidato.collider.TryGetComponent<CristalVehiculo>(out _))) &&
                (!incluirPeatones || candidato.collider.GetComponentInParent<PeatonCivil>() == null))
                continue;
            if ((jugador != null && objeto.IsChildOf(jugador)) || (zombi != null && objeto.IsChildOf(zombi)))
                continue;

            impacto = candidato;
            distanciaMenor = candidato.distance;
        }
        return distanciaMenor < float.PositiveInfinity;
    }

    void Impacto(RaycastHit hit)
    {
        CarController camioneta = hit.collider.GetComponentInParent<CarController>();
        if (camioneta != null && camioneta.DispararNeumatico(hit.collider, hit.point))
        {
            CrearChispas(hit.point);
            Finalizar();
            return;
        }

        if (rondaPosesion < 0)
        {
            if (hit.collider.TryGetComponent(out CristalVehiculo cristal))
                cristal.Golpear();
            else if (camioneta != null)
                camioneta.GetComponent<MontajeVehiculo>()?.RegistrarDisparo(hit.collider, hit.point, dir);
        }

        hit.collider.GetComponentInParent<AlarmaVehiculo>()?.Activar();

        if (rondaPosesion >= 0)
            ControlarZombi(hit.collider.transform);
        else
            DañarEnemigo(hit.collider.transform);

        CrearChispas(hit.point);
        Finalizar();
    }

    void Finalizar()
    {
        if (audioVuelo != null)
            audioVuelo.Stop();
        Destroy(gameObject);
    }

    void ControlarZombi(Transform golpeado)
    {
        if (golpeado.GetComponentInParent<Cadaver>() != null)
            return;
        PlayerController jugador = ignorar != null ? ignorar.GetComponent<PlayerController>() : null;
        if (jugador == null || jugador.DentroVehiculo || jugador.ZombiControlado != null)
            return;

        PeatonCivil ciudadano = golpeado.GetComponentInParent<PeatonCivil>();
        if (ciudadano != null)
        {
            jugador.ControlarCiudadano(ciudadano);
            return;
        }

        foreach (GestorEnemigos gestor in jugador.GetComponents<GestorEnemigos>())
        {
            if (gestor.RondaActual != rondaPosesion)
                continue;

            Transform zombi = gestor.ObtenerZombi(golpeado);
            if (zombi == null)
                continue;

            jugador.ControlarZombi(zombi);
            return;
        }
    }

    void DañarEnemigo(Transform golpeado)
    {
        if (golpeado.GetComponentInParent<Cadaver>() != null)
            return;
        PeatonCivil civil = golpeado.GetComponentInParent<PeatonCivil>();
        if (civil != null)
        {
            civil.RecibirDisparo();
            return;
        }
        VidaZombi vida = golpeado.GetComponentInParent<VidaZombi>();
        if (vida == null)
        {
            // Algunos zombis pueden estar colocados directamente en la escena.
            Animator animador = golpeado.GetComponentInParent<Animator>();
            if (animador == null)
                return;

            float baseY = animador.transform.position.y;
            float cabeza = baseY + 1.8f;
            foreach (Renderer renderer in animador.GetComponentsInChildren<Renderer>())
                cabeza = Mathf.Max(cabeza, renderer.bounds.max.y);

            vida = animador.gameObject.AddComponent<VidaZombi>();
            vida.Inicializar(null, cabeza - baseY);
        }

        vida.RecibirDisparo();
    }

    void CrearChispas(Vector3 posicion)
    {
        // Chispas de energía
        GameObject g = new GameObject("ImpactoEnergia");
        g.transform.position = posicion;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.duration = 0.3f;
        main.startLifetime = 0.4f;
        main.startSpeed = 5f;
        main.startSize = 0.15f;
        main.startColor = color;

        var em = ps.emission;
        em.rateOverTime = 0;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.1f;

        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ArmaEnergia.MaterialEnergia;

        ps.Play();
        Destroy(g, 2f);
    }
}
