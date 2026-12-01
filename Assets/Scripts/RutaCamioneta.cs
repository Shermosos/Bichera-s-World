using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class RutaCamioneta
{
    private const float Paso = 5f;
    private const int MaximoNodos = 2400;
    private static readonly Vector2Int[] Vecinos =
    {
        Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
    };

    private struct Casilla
    {
        public bool libre;
        public bool carretera;
        public Vector3 centro;
    }

    private static readonly Comparer<(float puntuacion, int orden, Vector2Int id)> OrdenDeBusqueda =
        Comparer<(float puntuacion, int orden, Vector2Int id)>.Create((a, b) =>
        {
            int porPuntuacion = a.puntuacion.CompareTo(b.puntuacion);
            return porPuntuacion != 0 ? porPuntuacion : a.orden.CompareTo(b.orden);
        });

    private static RutaCamioneta instancia;
    private readonly Dictionary<Vector2Int, Casilla> casillas = new();
    private readonly Dictionary<(Vector2Int, Vector2Int), bool> conexiones = new();
    private readonly RaycastHit[] suelo = new RaycastHit[24];
    private readonly Collider[] obstaculos = new Collider[32];
    private readonly Scene escena;
    private readonly Transform carreteras;

    private RutaCamioneta(Scene escena)
    {
        this.escena = escena;
        carreteras = GameObject.Find("RoadSystem")?.transform;
    }

    internal static RutaCamioneta Actual()
    {
        Scene escena = SceneManager.GetActiveScene();
        if (instancia == null || instancia.escena != escena)
            instancia = new RutaCamioneta(escena);
        return instancia;
    }

    internal IEnumerator Buscar(Vector3 origen, Vector3 destino, Vector3? bloqueo, List<Vector3> camino)
    {
        camino.Clear();
        if (!BuscarCasillaCercana(origen, out Vector2Int inicio) ||
            !BuscarCasillaCercana(destino, out Vector2Int meta))
            yield break;

        var pendientes = new SortedSet<(float puntuacion, int orden, Vector2Int id)>(OrdenDeBusqueda);
        var cerrados = new HashSet<Vector2Int>();
        var anterior = new Dictionary<Vector2Int, Vector2Int>();
        var costes = new Dictionary<Vector2Int, float> { [inicio] = 0f };
        int orden = 0;
        pendientes.Add((Vector2.Distance(inicio, meta), orden++, inicio));
        Vector2Int mejor = inicio;
        float mejorDistancia = Vector2.Distance(inicio, meta);

        while (pendientes.Count > 0 && cerrados.Count < MaximoNodos)
        {
            var candidato = pendientes.Min;
            pendientes.Remove(candidato);
            Vector2Int actual = candidato.id;
            if (!cerrados.Add(actual))
                continue;

            float distanciaMeta = Vector2.Distance(actual, meta);
            if (distanciaMeta < mejorDistancia)
            {
                mejor = actual;
                mejorDistancia = distanciaMeta;
            }
            if (actual == meta)
                break;

            Casilla desde = Obtener(actual);
            foreach (Vector2Int desplazamiento in Vecinos)
            {
                Vector2Int siguiente = actual + desplazamiento;
                if (cerrados.Contains(siguiente))
                    continue;

                Casilla hasta = Obtener(siguiente);
                if (!hasta.libre || !Conectar(actual, siguiente, desde.centro, hasta.centro))
                    continue;

                float paso = desplazamiento.x != 0 && desplazamiento.y != 0 ? 1.414f : 1f;
                float coste = costes[actual] + paso * (hasta.carretera ? 1f : 1.7f);
                if (bloqueo.HasValue)
                {
                    float distanciaBloqueo = Vector3.ProjectOnPlane(
                        hasta.centro - bloqueo.Value, Vector3.up).sqrMagnitude;
                    if (distanciaBloqueo < 100f)
                        coste += 18f * (1f - distanciaBloqueo / 100f);
                }
                if (costes.TryGetValue(siguiente, out float anteriorCoste) && coste >= anteriorCoste)
                    continue;

                costes[siguiente] = coste;
                anterior[siguiente] = actual;
                pendientes.Add((coste + Vector2.Distance(siguiente, meta), orden++, siguiente));
            }

            if (cerrados.Count % 20 == 0)
                yield return null;
        }

        if (mejor == inicio)
            yield break;

        for (Vector2Int cursor = mejor; cursor != inicio; cursor = anterior[cursor])
            camino.Add(Obtener(cursor).centro);
        camino.Add(Obtener(inicio).centro);
        camino.Reverse();
    }

    private bool Conectar(Vector2Int desde, Vector2Int hasta, Vector3 origen, Vector3 destino)
    {
        if (desde.x > hasta.x || (desde.x == hasta.x && desde.y > hasta.y))
            (desde, hasta) = (hasta, desde);
        var enlace = (desde, hasta);
        if (!conexiones.TryGetValue(enlace, out bool libre))
        {
            libre = Mathf.Abs(origen.y - destino.y) <= 1f && TramoLibre(origen, destino);
            conexiones.Add(enlace, libre);
        }
        return libre;
    }

    internal bool TramoLibre(Vector3 desde, Vector3 hasta)
    {
        int muestras = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(
            new Vector2(desde.x, desde.z), new Vector2(hasta.x, hasta.z)) / 2f));
        float altura = desde.y;
        for (int i = 1; i <= muestras; i++)
        {
            Vector3 punto = Vector3.Lerp(desde, hasta, (float)i / muestras);
            Casilla terreno = Medir(punto.x, punto.z);
            if (!terreno.libre || Mathf.Abs(terreno.centro.y - altura) > 1f)
                return false;
            altura = terreno.centro.y;
        }
        return true;
    }

    private bool BuscarCasillaCercana(Vector3 posicion, out Vector2Int id)
    {
        Vector2Int inicial = new(Mathf.RoundToInt(posicion.x / Paso), Mathf.RoundToInt(posicion.z / Paso));
        id = inicial;
        if (Obtener(inicial).libre)
            return true;

        float menorDistancia = float.PositiveInfinity;
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
        {
            var candidata = inicial + new Vector2Int(x, z);
            Casilla casilla = Obtener(candidata);
            if (!casilla.libre)
                continue;

            float distancia = (posicion - casilla.centro).sqrMagnitude;
            if (distancia < menorDistancia)
            {
                menorDistancia = distancia;
                id = candidata;
            }
        }
        return !float.IsPositiveInfinity(menorDistancia);
    }

    private Casilla Obtener(Vector2Int id)
    {
        if (!casillas.TryGetValue(id, out Casilla casilla))
        {
            casilla = Medir(id.x * Paso, id.y * Paso);
            casillas.Add(id, casilla);
        }
        return casilla;
    }

    private Casilla Medir(float x, float z)
    {
        int cantidad = Physics.RaycastNonAlloc(new Vector3(x, 35f, z), Vector3.down, suelo, 70f,
            ~0, QueryTriggerInteraction.Ignore);
        float altura = float.NegativeInfinity;
        bool carretera = false;
        for (int i = 0; i < cantidad; i++)
        {
            RaycastHit hit = suelo[i];
            bool esCarretera = carreteras != null && hit.collider.transform.IsChildOf(carreteras);
            if ((!esCarretera && hit.collider is not TerrainCollider) || hit.normal.y < 0.8f ||
                hit.point.y < altura)
                continue;
            altura = hit.point.y;
            carretera = esCarretera;
        }
        if (float.IsNegativeInfinity(altura))
            return default;

        Vector3 centro = new(x, altura, z);
        int ocupantes = Physics.OverlapBoxNonAlloc(centro + Vector3.up * 1.25f,
            new Vector3(1.45f, 0.8f, 1.45f), obstaculos, Quaternion.identity, ~0,
            QueryTriggerInteraction.Ignore);
        if (ocupantes == obstaculos.Length)
            return default;

        for (int i = 0; i < ocupantes; i++)
        {
            Collider collider = obstaculos[i];
            if (collider.attachedRigidbody == null && collider is not TerrainCollider &&
                collider.GetComponentInParent<VidaZombi>() == null &&
                (carreteras == null || !collider.transform.IsChildOf(carreteras)))
                return default;
        }
        return new Casilla { libre = true, carretera = carretera, centro = centro };
    }
}
