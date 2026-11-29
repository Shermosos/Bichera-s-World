using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GestorEnemigos : MonoBehaviour
{
    [Header("Referencias")]
    public Camera cam;
    public GameObject enemigoPrefab;

    [Header("Aparición en la carretera")]
    public int cantidad = 12;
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

    [Header("Apuntado")]
    public float distanciaApuntado = 40f;
    public Color colorResaltado = new Color(1f, 0f, 0f, 0.4f);
    public float escalaResaltado = 1.1f;

    class Enemigo
    {
        public GameObject cuerpo;
        public GameObject resaltado;

        // Patrulla en círculos
        public bool persiguiendo;
        public Vector3 centro;
        public float radio;
        public float angulo;
        public float sentido;
    }

    private readonly List<Enemigo> enemigos = new List<Enemigo>();
    private Enemigo objetivoActual;
    private Material materialResaltado;

    void Start()
    {
        if (cam == null) cam = Camera.main;

        if (enemigoPrefab == null)
        {
            Debug.LogError("GestorEnemigos: falta asignar el enemigo en 'Enemigo Prefab'.");
            return;
        }

        materialResaltado = new Material(Shader.Find("Sprites/Default"));
        materialResaltado.color = colorResaltado;

        for (int i = 0; i < cantidad; i++)
            CrearEnemigo(PosicionEnCarretera(i));
    }

    void Update()
    {
        Perseguir();
        Apuntar();
    }

    // ---------- APARICIÓN ----------

    // Reparte los enemigos a ambos lados del jugador, siguiendo el eje de la carretera
    Vector3 PosicionEnCarretera(int indice)
    {
        Vector3 eje = ejeCarretera; eje.y = 0f; eje.Normalize();
        Vector3 lateral = new Vector3(-eje.z, 0f, eje.x);
        Vector3 p = transform.position;

        for (int intento = 0; intento < 30; intento++)
        {
            float t = (indice + Random.value) / Mathf.Max(1, cantidad);
            float along = Mathf.Lerp(distanciaMinimaJugador, distanciaMaximaEje, t) * (indice % 2 == 0 ? 1f : -1f);
            p = transform.position + eje * along + lateral * Random.Range(-anchoCarretera / 2f, anchoCarretera / 2f);
            if (EsCarretera(p)) return p;
        }
        return p;
    }

    bool EsCarretera(Vector3 pos)
    {
        if (carretera == null) return true;
        Vector3 origen = new Vector3(pos.x, transform.position.y + 20f, pos.z);
        if (Physics.Raycast(origen, Vector3.down, out RaycastHit hit, 200f))
            return hit.collider.transform.IsChildOf(carretera);
        return false;
    }

    float BuscarSuelo(Vector3 posicion)
    {
        Vector3 origen = new Vector3(posicion.x, transform.position.y + 5f, posicion.z);
        if (Physics.Raycast(origen, Vector3.down, out RaycastHit hit, 100f))
            return hit.point.y;

        return transform.position.y - 1f;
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
        float sueloY = BuscarSuelo(posicion);

        GameObject cuerpo = Instantiate(enemigoPrefab, posicion, Quaternion.identity);
        cuerpo.name = "Enemigo";

        Bounds b = CalcularBounds(cuerpo);
        float desplazamiento = sueloY - b.min.y;
        cuerpo.transform.position += Vector3.up * desplazamiento;
        b.center += Vector3.up * desplazamiento;

        Rigidbody rb = cuerpo.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        if (cuerpo.GetComponentInChildren<Collider>() == null)
        {
            BoxCollider bc = cuerpo.AddComponent<BoxCollider>();
            Vector3 s = cuerpo.transform.lossyScale;
            bc.center = cuerpo.transform.InverseTransformPoint(b.center);
            bc.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
        }

        GameObject resaltado = GameObject.CreatePrimitive(PrimitiveType.Cube);
        resaltado.name = "Resaltado";
        Destroy(resaltado.GetComponent<Collider>());
        resaltado.transform.SetParent(cuerpo.transform, false);

        Vector3 escalaPadre = cuerpo.transform.lossyScale;
        resaltado.transform.localPosition = cuerpo.transform.InverseTransformPoint(b.center);
        resaltado.transform.localRotation = Quaternion.identity;
        resaltado.transform.localScale = new Vector3(
            b.size.x * escalaResaltado / escalaPadre.x,
            b.size.y * escalaResaltado / escalaPadre.y,
            b.size.z * escalaResaltado / escalaPadre.z);

        MeshRenderer mr = resaltado.GetComponent<MeshRenderer>();
        mr.sharedMaterial = materialResaltado;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        resaltado.SetActive(false);

        cuerpo.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        Enemigo nuevoEnemigo = new Enemigo { cuerpo = cuerpo, resaltado = resaltado };
        IniciarPatrulla(nuevoEnemigo);
        enemigos.Add(nuevoEnemigo);
    }

    // ---------- ELIMINAR (lo llama el proyectil) ----------

    public bool Eliminar(Transform golpeado)
    {
        Enemigo e = enemigos.Find(x => x.cuerpo != null && golpeado.IsChildOf(x.cuerpo.transform));
        if (e == null) return false;

        if (objetivoActual == e) objetivoActual = null;
        Destroy(e.cuerpo);
        enemigos.Remove(e);
        return true;
    }

    // ---------- PERSECUCIÓN ----------

    void Perseguir()
    {
        foreach (Enemigo e in enemigos)
        {
            if (e.cuerpo == null) continue;
            Transform t = e.cuerpo.transform;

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

    // ---------- APUNTADO ----------

    void Apuntar()
    {
        if (cam == null) return;

        Enemigo nuevo = null;

        // Ignora al propio jugador (cápsula y arma) para que no tape el rayo
        RaycastHit[] hits = Physics.RaycastAll(cam.transform.position, cam.transform.forward,
            distanciaApuntado, ~0, QueryTriggerInteraction.Ignore)
            .OrderBy(h => h.distance).ToArray();

        foreach (RaycastHit hit in hits)
        {
            Transform golpeado = hit.collider.transform;
            if (golpeado.IsChildOf(transform)) continue;
            nuevo = enemigos.Find(e => e.cuerpo != null && golpeado.IsChildOf(e.cuerpo.transform));
            break;
        }

        if (nuevo != objetivoActual)
        {
            if (objetivoActual != null && objetivoActual.resaltado != null)
                objetivoActual.resaltado.SetActive(false);

            if (nuevo != null)
                nuevo.resaltado.SetActive(true);

            objetivoActual = nuevo;
        }
    }
}