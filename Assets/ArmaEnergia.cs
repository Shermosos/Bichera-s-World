using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Ponlo en el objeto "Armaç" (el vacío que contiene el Assault Rifle).
// Se engancha solo a la cámara y dispara con el clic izquierdo.
public class ArmaEnergia : MonoBehaviour
{
    [Header("Referencias")]
    public Camera cam;
    public Transform puntoDisparo;            // Opcional: punta del cañón

    [Header("Posición en pantalla (relativa a la cámara)")]
    public Vector3 posicion = new Vector3(0.3f, -0.3f, 0.6f);
    public Vector3 rotacion = Vector3.zero;   // Prueba Y = 90 o -90 si apunta de lado
    public float escala = 1f;

    [Header("Disparo")]
    public float cadencia = 0.15f;            // Segundos entre disparos
    public float velocidadProyectil = 60f;
    public float alcance = 100f;
    public Color colorEnergia = new Color(0.2f, 0.9f, 1f, 1f);
    public GameObject proyectilPrefab;        // Opcional: si lo dejas vacío se crea uno de energía

    [Header("Munición")]
    [SerializeField, Min(1)] private int capacidadCargador = 30;
    [SerializeField, Min(0.1f)] private float duracionRecarga = 0.9f;
    [SerializeField] private TMP_Text contadorBalas;

    Transform jugador;
    float siguienteDisparo;
    private int balas;
    private float tiempoRecargaRestante;
    static Material matEnergia;

    void Awake()
    {
        jugador = transform.root;             // El jugador (Capsule) antes de mover el arma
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

    void Update()
    {
        if (tiempoRecargaRestante > 0f)
        {
            ActualizarRecarga();
            return;
        }

        if (balas < capacidadCargador && Keyboard.current?.uKey.wasPressedThisFrame == true)
        {
            tiempoRecargaRestante = duracionRecarga;
            ActualizarContador();
            return;
        }

        if (balas > 0 && Mouse.current != null && Mouse.current.leftButton.isPressed && Time.time >= siguienteDisparo)
        {
            siguienteDisparo = Time.time + cadencia;
            Disparar();
            balas--;
            ActualizarContador();
        }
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

    void Disparar()
    {
        Vector3 origen = puntoDisparo != null
            ? puntoDisparo.position
            : transform.position + cam.transform.forward * 0.6f;

        // Apuntar al centro de la pantalla
        Vector3 objetivo = cam.transform.position + cam.transform.forward * alcance;
        RaycastHit[] hits = Physics.RaycastAll(cam.transform.position, cam.transform.forward, alcance,
            ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(jugador)) continue;
            objetivo = h.point;
            break;
        }

        Vector3 dir = (objetivo - origen).normalized;

        GameObject p = proyectilPrefab != null ? Instantiate(proyectilPrefab, origen, Quaternion.LookRotation(dir))
                                               : CrearProyectil(origen);
        ProyectilEnergia pe = p.AddComponent<ProyectilEnergia>();
        pe.Iniciar(dir, velocidadProyectil, alcance, colorEnergia, jugador);

        // Fogonazo
        GameObject flash = new GameObject("Fogonazo");
        flash.transform.position = origen;
        Light l = flash.AddComponent<Light>();
        l.color = colorEnergia; l.intensity = 4f; l.range = 6f;
        Destroy(flash, 0.05f);
    }

    GameObject CrearProyectil(Vector3 pos)
    {
        if (matEnergia == null)
        {
            matEnergia = new Material(Shader.Find("Sprites/Default"));
            matEnergia.color = colorEnergia;
        }

        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        p.name = "ProyectilEnergia";
        Destroy(p.GetComponent<Collider>());
        p.transform.position = pos;
        p.transform.localScale = Vector3.one * 0.25f;
        p.GetComponent<MeshRenderer>().sharedMaterial = matEnergia;
        p.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        TrailRenderer tr = p.AddComponent<TrailRenderer>();
        tr.time = 0.25f;
        tr.widthMultiplier = 0.2f;
        tr.material = matEnergia;
        tr.startColor = colorEnergia;
        tr.endColor = new Color(colorEnergia.r, colorEnergia.g, colorEnergia.b, 0f);

        Light luz = p.AddComponent<Light>();
        luz.color = colorEnergia; luz.range = 5f; luz.intensity = 3f;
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

    public void Iniciar(Vector3 d, float v, float a, Color c, Transform ign)
    {
        dir = d; velocidad = v; alcance = a; color = c; ignorar = ign;
    }

    void Update()
    {
        float paso = velocidad * Time.deltaTime;

        RaycastHit[] hits = Physics.RaycastAll(transform.position, dir, paso + 0.1f,
            ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
        foreach (RaycastHit h in hits)
        {
            if (ignorar != null && h.collider.transform.IsChildOf(ignorar)) continue;
            Impacto(h);
            return;
        }

        transform.position += dir * paso;
        recorrido += paso;
        if (recorrido > alcance) Destroy(gameObject);
    }

    void Impacto(RaycastHit hit)
    {
        bool eliminado = false;
        GestorEnemigos gestor = FindFirstObjectByType<GestorEnemigos>();
        if (gestor != null) eliminado = gestor.Eliminar(hit.collider.transform);

        // Zombis puestos a mano en la escena: se borra el objeto que tiene el Animator
        if (!eliminado)
        {
            Animator anim = hit.collider.GetComponentInParent<Animator>();
            if (anim != null) Destroy(anim.gameObject);
        }

        // Chispas de energía
        GameObject g = new GameObject("ImpactoEnergia");
        g.transform.position = hit.point;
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
        Destroy(gameObject);
    }
}
