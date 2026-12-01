using UnityEngine;
using UnityEngine.InputSystem;

// Ponlo en el mismo objeto que tiene el Capsule Collider (tu Capsule/jugador).
public class ScriptSalto : MonoBehaviour
{
    public float fuerzaSalto = 7f;
    public float fuerzaSaltoPared = 7f;
    public float impulsoPared = 6f;
    public bool permitirSaltoPared = true;

    [Header("Detección")]
    public LayerMask capasValidas = ~0;   // Qué capas cuentan como suelo/pared
    public float radioSuelo = 0.25f;      // Tamaño de la zona que mira bajo los pies
    public float distanciaPared = 0.3f;   // A qué distancia del cuerpo detecta paredes
    public bool depurar = false;          // Actívalo para ver mensajes en la Console

    Rigidbody rb;
    Collider col;
    PlayerController jugador;
    bool enSuelo;
    bool enPared;
    Vector3 normalPared;

    void Start()
    {
        col = GetComponent<Collider>();
        rb = GetComponent<Rigidbody>();
        jugador = GetComponent<PlayerController>();

        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            Debug.LogWarning("ScriptSalto: el objeto no tenía Rigidbody, se ha añadido uno automáticamente.");
        }
    }

    void Update()
    {
        if (Keyboard.current == null || rb == null ||
            (jugador != null && (jugador.Muerto || jugador.ZombiControlado != null))) return;
        if (!Keyboard.current.spaceKey.wasPressedThisFrame) return;

        ComprobarContactos();

        if (depurar) Debug.Log("Salto -> suelo: " + enSuelo + " | pared: " + enPared);

        if (enSuelo)
        {
            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            rb.linearVelocity = v;

            rb.AddForce(Vector3.up * fuerzaSalto, ForceMode.Impulse);
        }
        else if (enPared && permitirSaltoPared)
        {
            rb.linearVelocity = Vector3.zero;

            rb.AddForce(
                Vector3.up * fuerzaSaltoPared + normalPared * impulsoPared,
                ForceMode.Impulse);
        }
    }

    // Mira directamente con física qué hay bajo los pies y alrededor del cuerpo
    void ComprobarContactos()
    {
        enSuelo = false;
        enPared = false;

        Bounds b = col != null ? col.bounds : new Bounds(transform.position, Vector3.one);

        // Suelo: cualquier collider (que no sea el propio jugador) bajo los pies
        Vector3 pies = new Vector3(b.center.x, b.min.y, b.center.z);
        Collider[] bajo = Physics.OverlapSphere(pies, radioSuelo, capasValidas, QueryTriggerInteraction.Ignore);
        foreach (Collider c in bajo)
        {
            if (c.transform.IsChildOf(transform)) continue;
            enSuelo = true;
            return;
        }

        // Pared: rayos en 8 direcciones horizontales
        float alcance = Mathf.Max(b.extents.x, b.extents.z) + distanciaPared;
        for (int i = 0; i < 8; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            RaycastHit[] hits = Physics.RaycastAll(b.center, dir, alcance, capasValidas, QueryTriggerInteraction.Ignore);

            foreach (RaycastHit h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;

                if (Mathf.Abs(h.normal.y) < 0.3f)   // Superficie casi vertical
                {
                    enPared = true;
                    normalPared = new Vector3(h.normal.x, 0f, h.normal.z).normalized;
                    return;
                }
            }
        }
    }
}
