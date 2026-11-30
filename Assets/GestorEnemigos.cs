using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GestorEnemigos : MonoBehaviour
{
    [Header("Referencias")]
    public GameObject enemigoPrefab;
    [SerializeField] private GameObject enemigoAlternativo;

    [System.Serializable]
    private struct Ronda
    {
        [Min(1)] public int cantidad;
    }

    [Header("Rondas")]
    [SerializeField] private Ronda[] rondas = System.Array.Empty<Ronda>();
    [SerializeField] private TMP_Text estadoRonda;
    [SerializeField] private AudioClip sonidoRondaCompletada;

    [Header("Aparición")]
    public int cantidad = 12;
    public float radioMaximo = 45f;
    public Transform carretera;                                  // Arrastra aquí RoadSystem (opcional)
    public Vector3 ejeCarretera = new Vector3(1f, 0f, 0f);       // Dirección de la carretera: (1,0,0)=X, (0,0,1)=Z
    public float anchoCarretera = 6f;                            // Ancho útil donde pueden aparecer
    public float distanciaMinimaJugador = 8f;
    public float distanciaMaximaEje = 80f;                       // Hasta dónde se reparten a lo largo de la carretera

    [Header("Persecución")]
    public float velocidad = 3.5f;
    public float distanciaDeteccion = 15f;
    public float distanciaParada = 1.1f;
    public float velocidadGiro = 8f;

    [Header("Patrulla (cuando no te ha detectado)")]
    public float velocidadPatrulla = 1.5f;
    public float radioPatrullaMin = 2f;       // Radio mínimo del círculo
    public float radioPatrullaMax = 5f;       // Radio máximo del círculo

    [Header("Contacto")]
    public bool reiniciarAlTocar = true;
    public float distanciaContacto = 1.3f;

    class Enemigo
    {
        public GameObject cuerpo;

        public bool persiguiendo;
        public Vector3 centro;
        public float radio;
        public float angulo;
        public float sentido;
    }

    private readonly List<Enemigo> enemigos = new List<Enemigo>();
    private PlayerController jugador;
    private AudioSource audioRondas;
    private int rondaActual;
    private int pendientesAparicion;
    private float siguienteIntento;
    private bool iniciado;

    void Start()
    {
        jugador = GetComponent<PlayerController>();

        if (enemigoPrefab == null)
        {
            Debug.LogError("GestorEnemigos: falta asignar el enemigo en 'Enemigo Prefab'.");
            return;
        }

        if (sonidoRondaCompletada != null)
        {
            audioRondas = gameObject.AddComponent<AudioSource>();
            audioRondas.playOnAwake = false;
            audioRondas.spatialBlend = 0f;
        }

        iniciado = true;
        pendientesAparicion = rondas.Length == 0 ? cantidad : rondas[0].cantidad;
        GenerarPendientes();
        ActualizarEstadoRonda();
    }

    void Update()
    {
        if (!iniciado)
            return;

        if (enemigos.RemoveAll(e => e.cuerpo == null) > 0)
            ActualizarEstadoRonda();

        if (pendientesAparicion > 0 && Time.time >= siguienteIntento)
            GenerarPendientes();

        if (rondas.Length > 0 && rondaActual < rondas.Length &&
            pendientesAparicion == 0 && enemigos.Count == 0 && Time.deltaTime > 0f)
        {
            rondaActual++;
            if (audioRondas != null)
                audioRondas.PlayOneShot(sonidoRondaCompletada);

            if (rondaActual < rondas.Length)
            {
                pendientesAparicion = rondas[rondaActual].cantidad;
                GenerarPendientes();
            }
            ActualizarEstadoRonda();
        }

        Perseguir();
    }

    void GenerarPendientes()
    {
        while (pendientesAparicion > 0 && BuscarPosicionInicial(out Vector3 posicion))
        {
            CrearEnemigo(posicion);
            pendientesAparicion--;
            Physics.SyncTransforms();
        }

        siguienteIntento = Time.time + 0.5f;
    }

    void ActualizarEstadoRonda()
    {
        if (estadoRonda == null || rondas.Length == 0)
            return;

        estadoRonda.text = rondaActual < rondas.Length
            ? $"Ronda {rondaActual + 1}/{rondas.Length}  ·  Zombis restantes: {enemigos.Count + pendientesAparicion}"
            : "Todas las rondas completadas";
    }

    // ---------- APARICIÓN ----------

    bool BuscarPosicionInicial(out Vector3 posicion)
    {
        Vector3 eje = new Vector3(ejeCarretera.x, 0f, ejeCarretera.z).normalized;
        Vector3 lateral = new Vector3(-eje.z, 0f, eje.x);
        Vector3 origenJugador = transform.position;
        float distanciaMinima = Mathf.Max(0f, distanciaMinimaJugador);

        for (int intento = 0; intento < 60; intento++)
        {
            Vector3 punto = origenJugador;
            if (carretera == null)
            {
                float angulo = Random.Range(0f, 2f * Mathf.PI);
                float maximo = Mathf.Max(distanciaMinima, radioMaximo);
                float distancia = Mathf.Sqrt(Random.Range(distanciaMinima * distanciaMinima, maximo * maximo));
                punto += new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * distancia;
            }
            else
            {
                float distancia = Random.Range(distanciaMinima, Mathf.Max(distanciaMinima, distanciaMaximaEje));
                float sentido = Random.value < 0.5f ? -1f : 1f;
                punto += eje * (distancia * sentido) + lateral * Random.Range(-anchoCarretera / 2f, anchoCarretera / 2f);
            }

            Vector3 origenRayo = punto + Vector3.up * 5f;
            if (!Physics.Raycast(origenRayo, Vector3.down, out RaycastHit hit, 25f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            if (hit.normal.y < 0.7f || (carretera != null && !hit.collider.transform.IsChildOf(carretera)))
                continue;

            Vector3 baseCuerpo = hit.point + Vector3.up * 0.45f;
            Vector3 cabeza = hit.point + Vector3.up * 1.55f;
            if (Physics.CheckCapsule(baseCuerpo, cabeza, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            posicion = hit.point;
            return true;
        }

        posicion = default;
        return false;
    }

    Bounds CalcularBounds(GameObject obj)
    {
        Renderer[] rs = obj.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0)
            return new Bounds(obj.transform.position, Vector3.one);

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++)
            b.Encapsulate(rs[i].bounds);
        return b;
    }

    void CrearEnemigo(Vector3 posicion)
    {
        GameObject prefab = enemigoAlternativo != null && Random.value < 0.2f
            ? enemigoAlternativo : enemigoPrefab;
        GameObject cuerpo = Instantiate(prefab, posicion, Quaternion.identity);
        cuerpo.name = "Enemigo";

        Bounds b = CalcularBounds(cuerpo);
        Vector3 desplazamiento = Vector3.up * (posicion.y - b.min.y);
        cuerpo.transform.position += desplazamiento;
        b.center += desplazamiento;

        Rigidbody rb = cuerpo.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        if (cuerpo.GetComponentInChildren<Collider>() == null)
        {
            BoxCollider bc = cuerpo.AddComponent<BoxCollider>();
            Vector3 s = cuerpo.transform.lossyScale;
            bc.center = cuerpo.transform.InverseTransformPoint(b.center);
            bc.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
        }

        cuerpo.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        Enemigo nuevoEnemigo = new Enemigo { cuerpo = cuerpo };
        IniciarPatrulla(nuevoEnemigo);
        enemigos.Add(nuevoEnemigo);
    }

    // ---------- ELIMINAR (lo llama el proyectil) ----------

    public bool Eliminar(Transform golpeado)
    {
        Enemigo e = BuscarEnemigo(golpeado);
        if (e == null) return false;

        if (jugador != null && jugador.ZombiControlado == e.cuerpo.transform)
            jugador.ControlarZombi(null);

        enemigos.Remove(e);
        e.cuerpo.SetActive(false);
        Destroy(e.cuerpo);
        ActualizarEstadoRonda();
        return true;
    }

    Enemigo BuscarEnemigo(Transform golpeado)
    {
        return enemigos.Find(e => e.cuerpo != null && golpeado.IsChildOf(e.cuerpo.transform));
    }

    public Transform ObtenerZombi(Transform golpeado)
    {
        return BuscarEnemigo(golpeado)?.cuerpo.transform;
    }

    // ---------- PERSECUCIÓN ----------

    void Perseguir()
    {
        foreach (Enemigo e in enemigos)
        {
            if (e.cuerpo == null) continue;
            Transform t = e.cuerpo.transform;
            if (jugador != null && jugador.ZombiControlado == t)
            {
                e.persiguiendo = true;
                continue;
            }

            Vector3 direccion = transform.position - t.position;
            direccion.y = 0f;
            float distancia = direccion.magnitude;

            if (reiniciarAlTocar && distancia <= distanciaContacto)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            // Fuera del alcance: da vueltas en círculo
            if (distancia > distanciaDeteccion)
            {
                if (e.persiguiendo)
                {
                    e.persiguiendo = false;
                    IniciarPatrulla(e);
                }
                Patrullar(e);
                continue;
            }

            e.persiguiendo = true;

            if (direccion.sqrMagnitude > 0.001f)
            {
                Quaternion giro = Quaternion.LookRotation(direccion);
                t.rotation = Quaternion.Slerp(t.rotation, giro, velocidadGiro * Time.deltaTime);
            }

            if (distancia > distanciaParada)
                t.position += direccion.normalized * velocidad * Time.deltaTime;
        }
    }

    // ---------- PATRULLA ----------

    // Crea un círculo que pasa justo por donde está el enemigo, siguiendo hacia donde mira
    void IniciarPatrulla(Enemigo e)
    {
        Transform t = e.cuerpo.transform;

        if (e.radio <= 0f)
        {
            e.radio = Random.Range(radioPatrullaMin, radioPatrullaMax);
            e.sentido = Random.value < 0.5f ? -1f : 1f;
        }

        Vector3 f = t.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
        f.Normalize();

        e.angulo = Mathf.Atan2(-e.sentido * f.x, e.sentido * f.z);
        e.centro = t.position - new Vector3(Mathf.Cos(e.angulo), 0f, Mathf.Sin(e.angulo)) * e.radio;
    }

    void Patrullar(Enemigo e)
    {
        Transform t = e.cuerpo.transform;

        e.angulo += e.sentido * (velocidadPatrulla / e.radio) * Time.deltaTime;

        Vector3 destino = e.centro + new Vector3(Mathf.Cos(e.angulo), 0f, Mathf.Sin(e.angulo)) * e.radio;
        destino.y = t.position.y;

        Vector3 tangente = new Vector3(-Mathf.Sin(e.angulo), 0f, Mathf.Cos(e.angulo)) * e.sentido;

        t.position = destino;
        t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(tangente), velocidadGiro * Time.deltaTime);
    }
}
