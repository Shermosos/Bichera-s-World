using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Ponlo en el objeto "Armaç" (el vacío que contiene el Assault Rifle).
// Se engancha solo a la cámara y dispara con el clic izquierdo.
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

    [Header("Disparo")]
    public float cadencia = 0.15f;            // Segundos entre disparos
    public float velocidadProyectil = 60f;
    public float alcance = 100f;
    public Color colorEnergia = new Color(0.2f, 0.9f, 1f, 1f);
    [SerializeField] private Color colorControl = new Color(0.74f, 0.2f, 1f, 1f);
    public GameObject proyectilPrefab;        // Opcional: si lo dejas vacío se crea uno de energía

    [Header("Munición")]
    [SerializeField, Min(1)] private int capacidadCargador = 30;
    [SerializeField, Min(0.1f)] private float duracionRecarga = 0.9f;
    [SerializeField] private TMP_Text contadorBalas;
    [SerializeField] private TMP_Text temporizadorControl;

    [Header("Sonidos")]
    [SerializeField] private AudioClip sonidoRecarga;
    [SerializeField] private AudioClip sonidoDisparo;

    Transform jugador;
    private AudioSource audioArma;
    private PlayerController controlador;
    private Renderer[] renderizadoresArma;
    private bool rifleOculto;
    float siguienteDisparo;
    private int balas;
    private int segundosControlMostrados;
    private float tiempoRecargaRestante;
    static Material matEnergia;

    void Awake()
    {
        jugador = transform.root;             // El jugador (Capsule) antes de mover el arma
        controlador = jugador.GetComponent<PlayerController>();
        renderizadoresArma = GetComponentsInChildren<Renderer>(true);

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
        transform.localPosition = posicion;
        transform.localRotation = Quaternion.Euler(rotacion);
        transform.localScale = Vector3.one * escala;

        balas = capacidadCargador;
        ActualizarContador();
    }

    void LateUpdate()
    {
        Transform zombi = controlador != null ? controlador.ZombiControlado : null;
        CambiarVisibilidadRifle(zombi != null);
        Mouse raton = Mouse.current;

        int segundos = controlador != null ? controlador.SegundosControlRestantes : 0;
        if (segundos != segundosControlMostrados)
        {
            segundosControlMostrados = segundos;
            if (temporizadorControl != null)
            {
                temporizadorControl.enabled = segundos > 0;
                if (segundos > 0)
                    temporizadorControl.text = $"Control del zombi: {segundos} s";
            }
        }

        if (zombi != null)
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

        if (tiempoRecargaRestante > 0f)
        {
            ActualizarRecarga();
            return;
        }

        if (balas < capacidadCargador && Keyboard.current?.uKey.wasPressedThisFrame == true)
        {
            tiempoRecargaRestante = duracionRecarga;
            ReproducirSonido(sonidoRecarga);
            ActualizarContador();
            return;
        }

        if (raton == null)
            return;

        if (raton.rightButton.wasPressedThisFrame)
        {
            Disparar(control: true);
        }
        else if (balas > 0 && raton.leftButton.isPressed && Time.time >= siguienteDisparo)
        {
            siguienteDisparo = Time.time + cadencia;
            Disparar(control: false);
            balas--;
            ActualizarContador();
        }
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
            transform.localPosition = posicion;
            transform.localRotation = Quaternion.Euler(rotacion);
            balas = capacidadCargador;
            ActualizarContador();
            return;
        }

        float movimiento = Mathf.Sin(Mathf.PI * tiempoRecargaRestante / duracionRecarga);
        transform.localPosition = posicion + new Vector3(0.025f, -0.09f, -0.06f) * movimiento;
        transform.localRotation = Quaternion.Euler(rotacion) *
            Quaternion.Euler(new Vector3(18f, -10f, 12f) * movimiento);
    }

    private void ActualizarContador()
    {
        if (contadorBalas == null)
            return;

        string estado = tiempoRecargaRestante > 0f ? "Recargando" : "Reserva ilimitada";
        contadorBalas.text = $"Balas {balas}  ·  {estado}";
    }

    void Disparar(bool control, Transform zombi = null)
    {
        Color color = zombi != null ? Color.black : control ? colorControl : colorEnergia;
        Vector3 origen = zombi != null
            ? cam.transform.position + cam.transform.forward * 0.15f
            : puntoDisparo != null ? puntoDisparo.position : transform.position + cam.transform.forward * 0.6f;

        // Apuntar al centro de la pantalla
        Vector3 objetivo = cam.transform.position + cam.transform.forward * alcance;
        RaycastHit[] hits = Physics.RaycastAll(cam.transform.position, cam.transform.forward, alcance,
            ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(jugador) ||
                (zombi != null && h.collider.transform.IsChildOf(zombi))) continue;
            objetivo = h.point;
            break;
        }

        Vector3 dir = (objetivo - origen).normalized;

        GameObject p = !control && zombi == null && proyectilPrefab != null
            ? Instantiate(proyectilPrefab, origen, Quaternion.LookRotation(dir))
            : CrearProyectil(origen, color);
        ProyectilEnergia pe = p.AddComponent<ProyectilEnergia>();
        pe.Iniciar(dir, velocidadProyectil, alcance, color, jugador, control, zombi);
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
        if (matEnergia == null)
        {
            matEnergia = new Material(Shader.Find("Sprites/Default"));
        }

        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        p.name = "ProyectilEnergia";
        Collider colliderProyectil = p.GetComponent<Collider>();
        colliderProyectil.enabled = false;
        Destroy(colliderProyectil);
        p.transform.position = pos;
        p.transform.localScale = Vector3.one * 0.25f;
        MeshRenderer esfera = p.GetComponent<MeshRenderer>();
        esfera.sharedMaterial = matEnergia;
        esfera.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        MaterialPropertyBlock propiedades = new MaterialPropertyBlock();
        propiedades.SetColor("_Color", color);
        esfera.SetPropertyBlock(propiedades);

        TrailRenderer tr = p.AddComponent<TrailRenderer>();
        tr.time = 0.25f;
        tr.widthMultiplier = 0.2f;
        tr.material = matEnergia;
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
    Vector3 dir;
    float velocidad, alcance, recorrido;
    Color color;
    Transform ignorar;
    Transform zombiEmisor;
    bool control;

    public void Iniciar(Vector3 d, float v, float a, Color c, Transform ign, bool controlar, Transform zombi)
    {
        dir = d; velocidad = v; alcance = a; color = c; ignorar = ign;
        control = controlar;
        zombiEmisor = zombi;
    }

    void Update()
    {
        float paso = velocidad * Time.deltaTime;
        if (paso <= 0f)
            return;

        RaycastHit[] hits = Physics.RaycastAll(transform.position, dir, paso + 0.1f,
            ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
        foreach (RaycastHit h in hits)
        {
            if (ignorar != null && h.collider.transform.IsChildOf(ignorar)) continue;
            if (zombiEmisor != null && h.collider.transform.IsChildOf(zombiEmisor)) continue;
            Impacto(h);
            return;
        }

        transform.position += dir * paso;
        recorrido += paso;
        if (recorrido > alcance) Destroy(gameObject);
    }

    void Impacto(RaycastHit hit)
    {
        if (control)
            ControlarZombi(hit.collider.transform);
        else
            EliminarEnemigo(hit.collider.transform);

        CrearChispas(hit.point);
        Destroy(gameObject);
    }

    void ControlarZombi(Transform golpeado)
    {
        PlayerController jugador = ignorar != null ? ignorar.GetComponent<PlayerController>() : null;
        if (jugador == null || jugador.ZombiControlado != null)
            return;

        foreach (GestorEnemigos gestor in jugador.GetComponents<GestorEnemigos>())
        {
            Transform zombi = gestor.ObtenerZombi(golpeado);
            if (zombi == null)
                continue;

            jugador.ControlarZombi(zombi);
            return;
        }
    }

    void EliminarEnemigo(Transform golpeado)
    {
        bool eliminado = false;
        foreach (GestorEnemigos gestor in FindObjectsByType<GestorEnemigos>())
        {
            if (!gestor.isActiveAndEnabled || !gestor.Eliminar(golpeado))
                continue;

            eliminado = true;
            break;
        }

        // Zombis puestos a mano en la escena: se borra el objeto que tiene el Animator
        if (!eliminado)
        {
            Animator anim = golpeado.GetComponentInParent<Animator>();
            if (anim != null) Destroy(anim.gameObject);
        }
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
        r.material = new Material(Shader.Find("Sprites/Default"));

        ps.Play();
        Destroy(g, 2f);
    }
}
