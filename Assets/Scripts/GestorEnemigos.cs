using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public class GestorEnemigos : MonoBehaviour
{
    private const float VolumenMusicaPartida = 0.25f;

    [Header("Referencias")]
    public GameObject enemigoPrefab;
    [SerializeField] private GameObject enemigoAlternativo;
    [SerializeField] private GameObject[] prefabsPeatones = System.Array.Empty<GameObject>();
    [SerializeField] private RuntimeAnimatorController controladorPeaton;
    [SerializeField] private AudioClip gritoPeatonMujer;
    [SerializeField] private AudioClip gritoPeatonHombre;
    [SerializeField, Min(0)] private int cantidadPeatones = 100;
    [Tooltip("Centros usados para repartir civiles por todo el mapa, incluida la calle norte.")]
    [SerializeField] private Vector3[] zonasPeatones = System.Array.Empty<Vector3>();

    [System.Serializable]
    private struct Ronda
    {
        [Min(1)] public int cantidad;
        public Vector3 centro;
        [Min(1f)] public float radio;
    }

    [Header("Rondas")]
    [SerializeField] private Ronda[] rondas = System.Array.Empty<Ronda>();
    [SerializeField] private TMP_Text estadoRonda;
    [SerializeField] private TMP_Text guiaZona;
    [SerializeField] private TMP_Text contadorPosesion;
    [SerializeField] private AudioClip sonidoRondaCompletada;
    [SerializeField] private bool mostrarCreditosAlGanar;
    [SerializeField, Min(1f)] private float radioCirculo = 4.5f;

    [Header("Audio")]
    [SerializeField] private AudioClip musicaShooter;
    [SerializeField] private AudioClip sonidoMuerteZombi;

    [Header("Aparición")]
    public int cantidad = 12;
    public float radioMaximo = 45f;
    [SerializeField] private Transform sueloCarreteras;
    [SerializeField, Min(0f)] private float separacionAparicion = 4f;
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
        public bool esZombiChica;
        public MontajeVehiculo camioneta;
        public MontajeVehiculo camionetaBuscada;
        public float buscarCamionetaDesde;

        public bool persiguiendo;
        public Vector3 centro;
        public float radio;
        public float angulo;
        public float sentido;
    }

    private readonly List<Enemigo> enemigos = new List<Enemigo>();
    private readonly List<Vector2> puntosUsados = new List<Vector2>();
    private PlayerController jugador;
    private AudioSource audioRondas;
    private AudioSource audioMusica;
    private bool musicaPausadaPorVictoria;
    private int rondaActual;
    private int pendientesAparicion;
    private float siguienteIntento;
    private float siguienteActualizacionHud;
    private bool iniciado;
    private bool esperandoZona;
    private bool creditosPendientes;
    private bool peatonesAvisadosEnRonda;
    private Vector3 centroCirculo;
    private LineRenderer circuloZona;
    private Material materialCirculo;
    private const int SegmentosCirculo = 56;
    private const int AparicionesPorFotograma = 5;

    public int RondaActual => rondaActual;
    internal AudioClip SonidoMuerteZombi => sonidoMuerteZombi;
    internal Transform UltimaZombiDeRonda
    {
        get
        {
            if (rondas.Length == 0 || esperandoZona || pendientesAparicion != 0 || enemigos.Count != 1)
                return null;

            Enemigo ultima = enemigos[0];
            return ultima.esZombiChica && ultima.cuerpo != null ? ultima.cuerpo.transform : null;
        }
    }

    private int balasPosesion;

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
            audioRondas.clip = sonidoRondaCompletada;
        }

        if (musicaShooter != null)
        {
            audioMusica = gameObject.AddComponent<AudioSource>();
            audioMusica.playOnAwake = false;
            audioMusica.spatialBlend = 0f;
            audioMusica.loop = true;
            audioMusica.volume = VolumenMusicaPartida;
            audioMusica.clip = musicaShooter;
            audioMusica.Play();
        }

        CrearPeatones();
        iniciado = true;
        if (rondas.Length > 0)
            PrepararRonda();
        else
        {
            pendientesAparicion = cantidad;
            GenerarPendientes();
        }
        ActualizarEstadoRonda();
    }

    void Update()
    {
        if (!iniciado)
            return;
        if (jugador != null && jugador.Muerto)
            return;

        if (creditosPendientes)
        {
            if (Time.timeScale > 0f && !AudioListener.pause && (audioRondas == null || !audioRondas.isPlaying))
            {
                creditosPendientes = false;
                MenuPrincipal.MostrarCreditosDeVictoria();
            }
            return;
        }

        if (musicaPausadaPorVictoria && !AudioListener.pause && !audioRondas.isPlaying)
        {
            audioMusica.UnPause();
            musicaPausadaPorVictoria = false;
        }

        if (enemigos.RemoveAll(e => e.cuerpo == null) > 0)
            ActualizarEstadoRonda();

        if (esperandoZona && Time.deltaTime > 0f &&
            HaciaZonaActual().sqrMagnitude <= radioCirculo * radioCirculo &&
            Mathf.Abs(transform.position.y - centroCirculo.y) <= 3f)
        {
            esperandoZona = false;
            circuloZona.enabled = false;
            ActualizarEstadoRonda();
        }

        if (!esperandoZona && pendientesAparicion > 0 && Time.time >= siguienteIntento && Time.deltaTime > 0f)
            GenerarPendientes();

        if (rondas.Length > 0 && rondaActual < rondas.Length &&
            pendientesAparicion == 0 && enemigos.Count == 0 && Time.deltaTime > 0f)
        {
            rondaActual++;
            ReproducirVictoria();

            if (rondaActual < rondas.Length)
                PrepararRonda();
            else
            {
                ActualizarBalasPosesion(0);
                creditosPendientes = mostrarCreditosAlGanar;
            }

            ActualizarEstadoRonda();
        }

        if (Time.time >= siguienteActualizacionHud)
            ActualizarEstadoRonda();

        Perseguir();
    }

    public void CambiarRadioVehiculo(bool activa)
    {
        if (audioMusica != null)
            audioMusica.volume = activa ? 0f : VolumenMusicaPartida;
    }

    public void MostrarContadorPosesion(bool visible)
    {
        if (contadorPosesion != null)
            contadorPosesion.enabled = visible;
    }

    void ReproducirVictoria()
    {
        if (audioRondas == null)
            return;

        if (audioMusica != null && !musicaPausadaPorVictoria)
        {
            audioMusica.Pause();
            musicaPausadaPorVictoria = true;
        }

        audioRondas.Play();
    }

    void PrepararRonda()
    {
        puntosUsados.Clear();
        peatonesAvisadosEnRonda = false;
        pendientesAparicion = rondas[rondaActual].cantidad;
        esperandoZona = true;
        siguienteIntento = Time.time;
        ReponerBalaPosesion();
        MostrarCirculo(rondas[rondaActual].centro);
    }

    void MostrarCirculo(Vector3 centro)
    {
        if (circuloZona == null)
        {
            GameObject marcador = new GameObject("Círculo de la ronda", typeof(LineRenderer));
            marcador.transform.SetParent(transform, false);
            circuloZona = marcador.GetComponent<LineRenderer>();
            materialCirculo = new Material(Shader.Find("Sprites/Default"));
            circuloZona.sharedMaterial = materialCirculo;
            circuloZona.useWorldSpace = true;
            circuloZona.loop = true;
            circuloZona.positionCount = SegmentosCirculo;
            circuloZona.widthMultiplier = 0.24f;
            circuloZona.startColor = Color.yellow;
            circuloZona.endColor = Color.yellow;
            circuloZona.shadowCastingMode = ShadowCastingMode.Off;
            circuloZona.receiveShadows = false;
        }

        centroCirculo = BuscarCentroCirculo(centro);
        for (int i = 0; i < SegmentosCirculo; i++)
        {
            Vector3 borde = centroCirculo + DesplazamientoCircular(i, SegmentosCirculo, radioCirculo);
            if (BuscarSueloValido(borde, out Vector3 suelo))
                borde.y = suelo.y;
            circuloZona.SetPosition(i, borde + Vector3.up * 0.18f);
        }
        circuloZona.enabled = true;
    }

    Vector3 BuscarCentroCirculo(Vector3 centro)
    {
        if (BuscarSueloValido(centro, out Vector3 suelo))
            return suelo;

        for (int distancia = 2; distancia <= 18; distancia += 2)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 punto = centro + DesplazamientoCircular(i, 12, distancia);
                if (BuscarSueloValido(punto, out suelo))
                    return suelo;
            }
        }

        return centro;
    }

    static Vector3 DesplazamientoCircular(int indice, int segmentos, float radio)
    {
        float angulo = 2f * Mathf.PI * indice / segmentos;
        return new Vector3(Mathf.Cos(angulo) * radio, 0f, Mathf.Sin(angulo) * radio);
    }

    void OnDestroy()
    {
        foreach (Enemigo enemigo in enemigos)
            if (enemigo.camioneta != null && enemigo.cuerpo != null)
                enemigo.camioneta.DesmontarZombi(enemigo.cuerpo.transform);
        if (materialCirculo != null)
            Destroy(materialCirculo);
    }

    public bool IntentarGastarBalaPosesion()
    {
        if (balasPosesion == 0)
            return false;

        ActualizarBalasPosesion(balasPosesion - 1);
        return true;
    }

    internal void ReponerBalaPosesion()
    {
        ActualizarBalasPosesion(1);
    }

    void ActualizarBalasPosesion(int cantidad)
    {
        balasPosesion = cantidad;
        if (contadorPosesion != null)
            contadorPosesion.text = $"Posesión: {balasPosesion}/1";
    }

    void GenerarPendientes()
    {
        int creados = 0;
        while (creados < AparicionesPorFotograma && pendientesAparicion > 0 &&
            BuscarPosicionInicial(out Vector3 posicion))
        {
            CrearEnemigo(posicion);
            puntosUsados.Add(new Vector2(posicion.x, posicion.z));
            pendientesAparicion--;
            creados++;
        }

        if (creados > 0)
            Physics.SyncTransforms();

        siguienteIntento = creados == AparicionesPorFotograma ? Time.time : Time.time + 0.5f;
    }

    void ActualizarEstadoRonda()
    {
        if (rondas.Length == 0)
            return;

        siguienteActualizacionHud = Time.time + 0.25f;
        if (rondaActual >= rondas.Length)
        {
            if (estadoRonda != null)
                estadoRonda.text = "Todas las rondas completadas";
            if (guiaZona != null)
                guiaZona.text = "";
            return;
        }

        if (estadoRonda != null)
            estadoRonda.text = $"Ronda {rondaActual + 1}/{rondas.Length}  ·  Zombis: {enemigos.Count + pendientesAparicion}";
        if (guiaZona == null)
            return;

        Vector3 haciaObjetivo = HaciaZonaActual();
        if (esperandoZona)
        {
            Transform puntoDeVistaRonda = jugador != null && jugador.ZombiControlado != null
                ? jugador.ZombiControlado : transform;
            Vector3 rumboLocal = puntoDeVistaRonda.InverseTransformDirection(haciaObjetivo);
            float angulo = Mathf.Atan2(rumboLocal.x, rumboLocal.z) * Mathf.Rad2Deg;
            float giro = Mathf.Abs(angulo);
            string indicacion = giro < 25f ? "Sigue recto"
                : giro > 155f ? "Da media vuelta"
                : angulo > 0f ? "Gira a la derecha" : "Gira a la izquierda";
            guiaZona.text = $"{indicacion} · {Mathf.CeilToInt(haciaObjetivo.magnitude)} m";
            return;
        }

        if (enemigos.Count == 0)
        {
            guiaZona.text = "Apareciendo zombis…";
            return;
        }

        Transform controlado = jugador != null ? jugador.ZombiControlado : null;
        Transform puntoDeVista = controlado != null ? controlado : transform;
        if (!BuscarZombiMasCercano(puntoDeVista, out haciaObjetivo))
        {
            guiaZona.text = "Controlas al último zombi";
            return;
        }

        Vector3 direccion = puntoDeVista.InverseTransformDirection(haciaObjetivo);
        string rumbo = Mathf.Abs(direccion.x) > Mathf.Abs(direccion.z)
            ? (direccion.x > 0f ? "derecha" : "izquierda")
            : (direccion.z > 0f ? "delante" : "detrás");
        guiaZona.text = $"Zombi a {Mathf.RoundToInt(haciaObjetivo.magnitude)} m · {rumbo}";
    }

    Vector3 HaciaZonaActual()
    {
        Transform puntoDeVista = jugador != null && jugador.ZombiControlado != null
            ? jugador.ZombiControlado : transform;
        Vector3 direccion = centroCirculo - puntoDeVista.position;
        direccion.y = 0f;
        return direccion;
    }

    bool BuscarZombiMasCercano(Transform puntoDeVista, out Vector3 direccion)
    {
        direccion = default;
        float distanciaMinima = float.PositiveInfinity;
        foreach (Enemigo enemigo in enemigos)
        {
            if (enemigo.cuerpo == null || enemigo.cuerpo.transform == puntoDeVista)
                continue;

            Vector3 candidato = enemigo.cuerpo.transform.position - puntoDeVista.position;
            candidato.y = 0f;
            if (candidato.sqrMagnitude >= distanciaMinima)
                continue;

            direccion = candidato;
            distanciaMinima = candidato.sqrMagnitude;
        }
        return distanciaMinima < float.PositiveInfinity;
    }

    // ---------- APARICIÓN ----------

    bool BuscarPosicionInicial(out Vector3 posicion)
    {
        Vector3 eje = new Vector3(ejeCarretera.x, 0f, ejeCarretera.z).normalized;
        Vector3 lateral = new Vector3(-eje.z, 0f, eje.x);
        Vector3 origenJugador = transform.position;
        float distanciaMinima = Mathf.Max(0f, distanciaMinimaJugador);
        float separacionCuadrada = separacionAparicion * separacionAparicion;
        Vector2 jugadorPlano = new Vector2(origenJugador.x, origenJugador.z);

        for (int intento = 0; intento < 240; intento++)
        {
            Vector3 punto = origenJugador;
            if (rondas.Length > 0)
            {
                Ronda ronda = rondas[rondaActual];
                Vector2 desplazamiento = Random.insideUnitCircle * ronda.radio;
                punto = ronda.centro + new Vector3(desplazamiento.x, 0f, desplazamiento.y);
            }
            else if (carretera == null)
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

            Vector2 puntoPlano = new Vector2(punto.x, punto.z);
            if ((puntoPlano - jugadorPlano).sqrMagnitude < distanciaMinima * distanciaMinima ||
                HayPuntoCercano(puntoPlano, separacionCuadrada))
                continue;

            if (!BuscarSueloValido(punto, out Vector3 suelo))
                continue;

            Vector3 baseCuerpo = suelo + Vector3.up * 0.55f;
            Vector3 cabeza = suelo + Vector3.up * 1.65f;
            if (Physics.CheckCapsule(baseCuerpo, cabeza, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            posicion = suelo;
            return true;
        }

        posicion = default;
        return false;
    }

    bool HayPuntoCercano(Vector2 punto, float separacionCuadrada)
    {
        foreach (Vector2 usado in puntosUsados)
        {
            if ((usado - punto).sqrMagnitude < separacionCuadrada)
                return true;
        }
        return false;
    }

    bool BuscarSueloValido(Vector3 punto, out Vector3 suelo)
    {
        suelo = default;
        Vector3 origenRayo = punto + Vector3.up * 100f;
        if (!Physics.Raycast(origenRayo, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore)
            || hit.normal.y < 0.7f)
            return false;

        Transform superficie = hit.collider.transform;
        bool sobreCarretera = sueloCarreteras != null && superficie.IsChildOf(sueloCarreteras);
        bool sueloValido = carretera != null
            ? superficie.IsChildOf(carretera)
            : hit.collider is TerrainCollider || sobreCarretera;
        suelo = hit.point;
        return sueloValido;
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
        cuerpo.AddComponent<VidaZombi>().Inicializar(this, b.max.y - cuerpo.transform.position.y);

        Enemigo nuevoEnemigo = new Enemigo
        {
            cuerpo = cuerpo,
            esZombiChica = enemigoAlternativo != null && prefab == enemigoAlternativo
        };
        IniciarPatrulla(nuevoEnemigo);
        enemigos.Add(nuevoEnemigo);

        if (!peatonesAvisadosEnRonda)
        {
            peatonesAvisadosEnRonda = true;
            PeatonCivil.Evacuar(BuscarZonasSegurasPeatones());
        }
    }

    private void CrearPeatones()
    {
        if (cantidadPeatones <= 0 || prefabsPeatones == null || prefabsPeatones.Length == 0 ||
            controladorPeaton == null || sueloCarreteras == null)
            return;

        List<Vector3> candidatas = MuestrearTodaLaRedDeCarreteras();
        var posiciones = new List<Vector2>();
        while (posiciones.Count < cantidadPeatones && candidatas.Count > 0)
        {
            // Escoger siempre el punto más alejado de los ya usados produce una
            // distribución uniforme incluso en calles largas como la del norte.
            int mejorIndice = 0;
            float mejorSeparacion = float.NegativeInfinity;
            for (int i = 0; i < candidatas.Count; i++)
            {
                Vector2 punto = new(candidatas[i].x, candidatas[i].z);
                float separacion = posiciones.Count == 0 ? Random.value * 100f : float.PositiveInfinity;
                foreach (Vector2 usada in posiciones)
                    separacion = Mathf.Min(separacion, (punto - usada).sqrMagnitude);
                if (separacion > mejorSeparacion)
                {
                    mejorSeparacion = separacion;
                    mejorIndice = i;
                }
            }
            Vector3 suelo = candidatas[mejorIndice];
            candidatas.RemoveAt(mejorIndice);

            Vector2 puntoPlano = new(suelo.x, suelo.z);
            if (jugador != null && Vector2.Distance(puntoPlano,
                new Vector2(jugador.transform.position.x, jugador.transform.position.z)) < 14f)
                continue;

            bool separado = true;
            foreach (Vector2 usado in posiciones)
                if ((usado - puntoPlano).sqrMagnitude < 36f)
                {
                    separado = false;
                    break;
                }
            if (!separado)
                continue;

            Vector3 pies = suelo + Vector3.up * 0.35f;
            Vector3 cabeza = suelo + Vector3.up * 1.4f;
            if (Physics.CheckCapsule(pies, cabeza, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            GameObject prefab = prefabsPeatones[Random.Range(0, prefabsPeatones.Length)];
            if (prefab == null)
                continue;

            GameObject peaton = Instantiate(prefab, suelo, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            Bounds bounds = CalcularBounds(peaton);
            peaton.transform.position += Vector3.up * (suelo.y - bounds.min.y);
            peaton.name = "Peatón civil";
            bool esMujer = prefab.name.Contains("f_");
            peaton.AddComponent<PeatonCivil>().Inicializar(controladorPeaton, esMujer,
                gritoPeatonMujer, gritoPeatonHombre);
            posiciones.Add(puntoPlano);
        }
    }

    private List<Vector3> MuestrearTodaLaRedDeCarreteras()
    {
        var puntos = new List<Vector3>();
        Collider[] tramos = sueloCarreteras.GetComponentsInChildren<Collider>(true);
        if (tramos.Length == 0)
            return puntos;

        Bounds limites = tramos[0].bounds;
        for (int i = 1; i < tramos.Length; i++)
            limites.Encapsulate(tramos[i].bounds);

        const float paso = 5f;
        for (float x = limites.min.x; x <= limites.max.x; x += paso)
        for (float z = limites.min.z; z <= limites.max.z; z += paso)
        {
            Vector3 muestra = new(x + Random.Range(-2.5f, 2.5f), limites.max.y, z + Random.Range(-2.5f, 2.5f));
            if (!Physics.Raycast(muestra + Vector3.up * 100f, Vector3.down, out RaycastHit hit,
                250f, ~0, QueryTriggerInteraction.Ignore) ||
                !hit.collider.transform.IsChildOf(sueloCarreteras) || hit.normal.y < 0.7f)
                continue;

            Vector3 pies = hit.point + Vector3.up * 0.35f;
            Vector3 cabeza = hit.point + Vector3.up * 1.4f;
            if (!Physics.CheckCapsule(pies, cabeza, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                puntos.Add(hit.point);
        }
        return puntos;
    }

    private List<Vector3> BuscarZonasSegurasPeatones()
    {
        List<Vector3> muestras = MuestrearTodaLaRedDeCarreteras();
        var refugios = new List<Vector3>();
        Vector3[] sectores = zonasPeatones != null && zonasPeatones.Length > 0
            ? zonasPeatones : new[] { transform.position };

        // Reserva al menos un refugio cercano para cada sector del mapa.
        foreach (Vector3 sector in sectores)
        {
            int mejor = -1;
            float mejorPuntuacion = float.NegativeInfinity;
            for (int i = 0; i < muestras.Count; i++)
            {
                float proximidad = Vector3.ProjectOnPlane(muestras[i] - sector, Vector3.up).magnitude;
                if (proximidad > 70f)
                    continue;
                float distanciaAmenaza = 250f;
                foreach (Enemigo enemigo in enemigos)
                    if (enemigo.cuerpo != null)
                        distanciaAmenaza = Mathf.Min(distanciaAmenaza,
                            Vector3.ProjectOnPlane(muestras[i] - enemigo.cuerpo.transform.position, Vector3.up).magnitude);
                float puntuacion = distanciaAmenaza * 2f - proximidad;
                if (puntuacion > mejorPuntuacion)
                {
                    mejorPuntuacion = puntuacion;
                    mejor = i;
                }
            }

            if (mejor >= 0)
            {
                refugios.Add(muestras[mejor]);
                muestras.RemoveAt(mejor);
            }
        }

        if (refugios.Count == 0)
            refugios.Add(transform.position);
        return refugios;
    }

    // ---------- ELIMINAR ----------

    public bool Eliminar(Transform golpeado, Rigidbody vehiculo = null)
    {
        Enemigo e = BuscarEnemigo(golpeado);
        if (e == null) return false;

        if (jugador != null && jugador.ZombiControlado == e.cuerpo.transform)
            jugador.ControlarZombi(null);

        if (e.camioneta != null)
            e.camioneta.DesmontarZombi(e.cuerpo.transform);
        ReproducirMuerteZombi(e.cuerpo.transform.position);
        enemigos.Remove(e);
        foreach (Collider zona in e.cuerpo.GetComponentsInChildren<Collider>())
            zona.enabled = false;
        VidaZombi vida = e.cuerpo.GetComponent<VidaZombi>();
        if (vida != null)
            vida.Retirar();
        Animator avatar = e.cuerpo.GetComponentInChildren<Animator>();
        float duracion = 1f;
        if (avatar != null && controladorPeaton != null)
        {
            avatar.runtimeAnimatorController = controladorPeaton;
            avatar.applyRootMotion = false;
            avatar.speed = 1f;
            avatar.Play("Base Layer.Fall Flat", 0, 0f);
            avatar.Update(0f);
            duracion = avatar.GetCurrentAnimatorStateInfo(0).length;
        }
        var cadaver = e.cuerpo.AddComponent<Cadaver>();
        if (vehiculo != null)
            cadaver.ActivarFisica(avatar, vehiculo);
        cadaver.EsperarCaida(duracion);
        if (enemigos.Count == 0 && pendientesAparicion == 0)
            PeatonCivil.VolverAZonasDePaseo();
        ActualizarEstadoRonda();
        return true;
    }

    void ReproducirMuerteZombi(Vector3 posicion)
    {
        if (sonidoMuerteZombi == null)
            return;

        GameObject emisor = new GameObject("Sonido de zombi");
        emisor.transform.position = posicion;
        AudioSource audioZombi = emisor.AddComponent<AudioSource>();
        audioZombi.playOnAwake = false;
        audioZombi.spatialBlend = 1f;
        audioZombi.minDistance = 6f;
        audioZombi.maxDistance = 40f;
        audioZombi.clip = sonidoMuerteZombi;
        audioZombi.Play();
        Destroy(emisor, sonidoMuerteZombi.length);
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
        Transform controlado = jugador != null ? jugador.ZombiControlado : null;
        Vector3 posicionObjetivo = controlado != null ? controlado.position : transform.position;

        foreach (Enemigo e in enemigos)
        {
            if (e.cuerpo == null) continue;
            Transform t = e.cuerpo.transform;
            if (controlado == t)
            {
                if (e.camioneta != null)
                {
                    e.camioneta.DesmontarZombi(t);
                    e.camioneta = null;
                }
                e.persiguiendo = true;
                continue;
            }

            if (e.camioneta != null && e.camioneta.isActiveAndEnabled)
                continue;
            e.camioneta = null;

            if (e.esZombiChica && Time.deltaTime > 0f && BuscarYMontarCamioneta(e))
                continue;

            Vector3 direccion = posicionObjetivo - t.position;
            direccion.y = 0f;
            float distancia = direccion.magnitude;

            if (Time.deltaTime > 0f && distancia <= distanciaContacto)
            {
                if (controlado != null && Mathf.Abs(posicionObjetivo.y - t.position.y) <= distanciaContacto)
                {
                    if (jugador.EsCiudadanoControlado)
                    {
                        jugador.ControlarZombi(null);
                        PeatonCivil civil = controlado.GetComponent<PeatonCivil>();
                        if (civil != null)
                            Destroy(civil.gameObject);
                        continue;
                    }
                    Eliminar(controlado);
                    return;
                }

                if (controlado == null && reiniciarAlTocar)
                {
                    if (jugador != null)
                        jugador.RecibirGolpeZombi();
                    else
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    return;
                }
            }

            if (AlarmaVehiculo.BuscarObjetivo(t.position, out Vector3 objetivoAlarma))
            {
                direccion = objetivoAlarma - t.position;
                direccion.y = 0f;
                distancia = direccion.magnitude;
            }
            // Fuera del alcance: da vueltas en círculo
            else if (controlado == null && rondas.Length == 0 && distancia > distanciaDeteccion)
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

    private bool BuscarYMontarCamioneta(Enemigo enemigo)
    {
        Transform zombi = enemigo.cuerpo.transform;
        if (Time.time >= enemigo.buscarCamionetaDesde)
        {
            enemigo.camionetaBuscada = MontajeVehiculo.BuscarCamionetaLibre(zombi.position, 70f);
            enemigo.buscarCamionetaDesde = Time.time + 0.6f;
        }

        MontajeVehiculo candidata = enemigo.camionetaBuscada;
        if (candidata == null || !candidata.isActiveAndEnabled)
            return false;

        if (candidata.MontarZombi(zombi, jugador, out bool esperandoPuerta))
        {
            enemigo.camioneta = candidata;
            enemigo.camionetaBuscada = null;
            return true;
        }

        if (esperandoPuerta)
            return true;

        Vector3 puntoAcceso = candidata.SiguientePuntoDeAcceso(zombi.position);
        Vector3 direccion = puntoAcceso - zombi.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.12f)
            return false;

        Vector3 avance = direccion.normalized;
        if (ProyectilEnergia.BuscarImpacto(zombi.position + Vector3.up * 0.65f,
            avance, Mathf.Min(1.3f, direccion.magnitude), zombi, candidata.transform, out RaycastHit obstaculo))
        {
            Vector3 normal = Vector3.ProjectOnPlane(obstaculo.normal, Vector3.up).normalized;
            Vector3 tangente = Vector3.Cross(Vector3.up, normal);
            if (Vector3.Dot(tangente, avance) < -0.02f)
                tangente = -tangente;
            avance = (tangente + normal * 0.3f).normalized;
        }

        zombi.rotation = Quaternion.Slerp(zombi.rotation, Quaternion.LookRotation(avance), velocidadGiro * Time.deltaTime);
        zombi.position += avance * Mathf.Min(velocidad * Time.deltaTime, direccion.magnitude);
        return true;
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
