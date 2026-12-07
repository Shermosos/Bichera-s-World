using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

[DefaultExecutionOrder(10)]
public class ArmaEnergia : MonoBehaviour
{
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
    float siguienteDisparo;
    private int balas;
    private int reserva;
    private int segundosControlMostrados;
    private float tiempoRecargaRestante;
    private Vector3 desplazamientoRecarga;
    private Quaternion giroRecarga = Quaternion.identity;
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
        ActualizarContador();
    }

    void LateUpdate()
    {
        if (controlador != null && controlador.Muerto)
        {
            ActualizarAvatarAgarre(null);
            return;
        }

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

        if (balas < CapacidadCargador && reserva > 0 && teclado?.uKey.wasPressedThisFrame == true)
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

        Quaternion giro = Quaternion.Euler(rotacion) * giroRecarga;
        AgarreRifle agarreActual = controlador != null && controlador.EsCiudadanoControlado ? agarreCiudadano : agarre;
        if (controlador != null && !controlador.DentroVehiculo && agarreActual != null && agarreActual.Disponible)
        {
            float escalaLocal = controlador.EsCiudadanoControlado
                ? escala * agarreActual.EscalaAvatar / cam.transform.lossyScale.x : escala;
            transform.localScale = Vector3.one * escalaLocal;
            agarreActual.Colocar(transform, cam.transform, desplazamientoRecarga, giro, controlador.Corriendo);
            return;
        }

        transform.localScale = Vector3.one * escala;
        transform.SetLocalPositionAndRotation(posicion + desplazamientoRecarga, giro);
    }

    private void ActualizarContador()
    {
        if (contadorBalas == null)
            return;

        string cargador = tiempoRecargaRestante > 0f ? "Recargando" : $"Balas {balas}/{CapacidadCargador}";
        contadorBalas.text = $"{cargador}  ·  Reserva {reserva}/{CapacidadReserva}";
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
        if (zombi == null)
            ReproducirSonido(sonidoDisparo);

        // Fogonazo
        GameObject flash = new GameObject("Fogonazo");
        flash.transform.position = origen;
        Light l = flash.AddComponent<Light>();
        l.color = color; l.intensity = 4f; l.range = 6f;
        Destroy(flash, 0.05f);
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
                (!incluirNeumaticos || !CarController.EsZonaImpactoNeumatico(candidato.collider)) &&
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
