using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class PeatonCivil : MonoBehaviour
{
    private static readonly List<PeatonCivil> peatones = new();
    private static readonly Dictionary<Material, Material> materialesUrp = new();
    private static VidaZombi[] zombisConocidos = System.Array.Empty<VidaZombi>();
    private static float siguienteActualizacionZombis;
    private static readonly int Caminar = Animator.StringToHash("Base Layer.Walking Left Turn");
    private static readonly int Correr = Animator.StringToHash("Base Layer.Fast Run");
    private static readonly int Reposo = Animator.StringToHash("Base Layer.Idle");

    private readonly List<Vector3> camino = new();
    private readonly List<Vector3> caminoNuevo = new();
    private readonly List<Vector3> refugios = new();
    private readonly Collider[] amenazasCercanas = new Collider[24];
    private Animator animador;
    private DialogosCivil dialogos;
    private bool refugioAnunciado;
    private AudioSource audioGrito;
    private RutaCamioneta mapa;
    private Transform calles;
    private Coroutine calculoRuta;
    private Vector3 destinoPaseo;
    private Vector3 zonaPaseo;
    private bool regresando;
    private bool retirado;
    private Renderer[] renderizadores;
    private Collider[] colisionadores;
    private float siguienteRevisionPresencia;
    private static readonly Plane[] planosCamara = new Plane[6];
    private static int fotogramaCamara = -1;

    internal static Vector3 PosicionJugador()
    {
        Camera camara = Camera.main;
        return camara != null ? camara.transform.position : Vector3.zero;
    }

    internal static bool EnVista(Vector3 posicion)
    {
        Camera camara = Camera.main;
        if (camara == null)
            return true;
        // Incluye el cuerpo entero y un margen para los bordes de pantalla.
        if (fotogramaCamara != Time.frameCount)
        {
            GeometryUtility.CalculateFrustumPlanes(camara, planosCamara);
            fotogramaCamara = Time.frameCount;
        }
        return GeometryUtility.TestPlanesAABB(planosCamara,
            new Bounds(posicion + Vector3.up, new Vector3(3f, 4f, 3f)));
    }

    private void MostrarCuerpo(bool visible)
    {
        retirado = !visible;
        foreach (Renderer renderizador in renderizadores)
            renderizador.forceRenderingOff = !visible;
        foreach (Collider colisionador in colisionadores)
            colisionador.enabled = visible;
        if (animador != null)
            animador.enabled = visible;
        dialogos?.Presencia(visible);
    }
    private Vector3 zonaSegura;
    private Vector3 centroRefugio;
    private float velocidadCaminar = 1.45f;
    private float velocidadHuida = 8f;
    private float siguientePaseo;
    private float siguienteIntentoRuta;
    private float comprobarProgresoDesde;
    private float siguienteComprobacionAmenaza;
    private Vector3 posicionAnterior;
    private int puntoRuta;
    private int refugioActual;
    private int estadoAnimacion;
    private bool iniciado;
    private bool huyendo;
    private bool gritoReproducido;
    private bool controladoPorJugador;
    private bool muriendo;
    private readonly List<Transform> apoyosMuerte = new();
    private float alturaSueloMuerte;
    private bool ajustarMuerteAlSuelo;
    private Vector3 escalaOriginal;

    private void OnEnable() => peatones.Add(this);

    private void OnDisable()
    {
        peatones.Remove(this);
        if (calculoRuta != null)
            StopCoroutine(calculoRuta);
    }

    internal static void Evacuar(IReadOnlyList<Vector3> destinos)
    {
        if (destinos == null || destinos.Count == 0)
            return;

        for (int i = 0; i < peatones.Count; i++)
            if (peatones[i] != null && !peatones[i].muriendo && !peatones[i].controladoPorJugador)
                peatones[i].IniciarHuida(destinos, i % destinos.Count);
    }

    internal static void VolverAZonasDePaseo()
    {
        foreach (PeatonCivil peaton in peatones)
        {
            if (peaton == null || peaton.muriendo || !peaton.iniciado || !peaton.huyendo)
                continue;

            peaton.regresando = true;
            peaton.CambiarRefugio(peaton.refugioActual);
            peaton.zonaSegura = peaton.zonaPaseo;
            peaton.gritoReproducido = false;
            peaton.audioGrito?.Stop();
            peaton.dialogos?.Reaccionar(DialogosCivil.Evento.Fin);
        }
    }

    internal void Inicializar(RuntimeAnimatorController controlador, bool esMujer,
        AudioClip gritoMujer, AudioClip gritoHombre)
    {
        transform.localScale *= Random.Range(0.94f, 1.08f);
        escalaOriginal = transform.localScale;
        velocidadCaminar = Random.Range(1.25f, 1.8f);
        velocidadHuida = Random.Range(7.2f, 9.2f);
        Color variacionRopa = Color.HSVToRGB(Random.value, Random.Range(0.25f, 0.7f),
            Random.Range(0.65f, 1f));

        ConfigurarRenderizado(transform);
        foreach (LODGroup grupo in GetComponentsInChildren<LODGroup>(true))
        {
            grupo.enabled = true;
            grupo.ForceLOD(-1);
        }

        foreach (Renderer renderizador in GetComponentsInChildren<Renderer>(true))
        {
            renderizador.enabled = true;
            renderizador.forceRenderingOff = false;
            Material[] materiales = renderizador.sharedMaterials;
            for (int i = 0; i < materiales.Length; i++)
            {
                materiales[i] = ConvertirMaterialUrp(materiales[i]);
                if (materiales[i] == null || !materiales[i].name.Contains("csl"))
                    continue;

                Color baseRopa = materiales[i].HasProperty("_BaseColor")
                    ? materiales[i].GetColor("_BaseColor") : Color.white;
                var propiedades = new MaterialPropertyBlock();
                propiedades.SetColor("_BaseColor", Color.Lerp(baseRopa, variacionRopa, 0.48f));
                renderizador.SetPropertyBlock(propiedades, i);
            }
            renderizador.sharedMaterials = materiales;
        }

        animador = GetComponentInChildren<Animator>(true);
        if (animador != null)
        {
            animador.enabled = true;
            animador.runtimeAnimatorController = controlador;
            animador.applyRootMotion = false;
            animador.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        if (GetComponent<Collider>() == null)
        {
            var capsula = gameObject.AddComponent<CapsuleCollider>();
            capsula.height = 1.75f;
            capsula.radius = 0.32f;
            capsula.center = Vector3.up * 0.88f;
            capsula.isTrigger = true;
        }
        else
        {
            foreach (Collider colisionador in GetComponents<Collider>())
                colisionador.isTrigger = true;
        }

        Rigidbody cuerpo = GetComponent<Rigidbody>();
        if (cuerpo == null)
            cuerpo = gameObject.AddComponent<Rigidbody>();
        cuerpo.isKinematic = true;
        cuerpo.useGravity = false;
        cuerpo.constraints = RigidbodyConstraints.FreezeRotation;

        AudioClip grito = esMujer ? gritoMujer : gritoHombre;
        if (grito != null)
        {
            audioGrito = gameObject.AddComponent<AudioSource>();
            audioGrito.playOnAwake = false;
            audioGrito.clip = grito;
            audioGrito.spatialBlend = 1f;
            audioGrito.rolloffMode = AudioRolloffMode.Linear;
            audioGrito.minDistance = 3f;
            audioGrito.maxDistance = 28f;
            audioGrito.volume = 0.8f;
        }

        mapa = RutaCamioneta.Actual();
        calles = GameObject.Find("RoadSystem")?.transform;
        siguientePaseo = Time.time;
        posicionAnterior = transform.position;
        zonaPaseo = transform.position;
        iniciado = true;
        renderizadores = GetComponentsInChildren<Renderer>(true);
        colisionadores = GetComponentsInChildren<Collider>(true);
        dialogos = gameObject.AddComponent<DialogosCivil>();
        dialogos.Inicializar(Mathf.Max(0, peatones.IndexOf(this)), esMujer);
        MostrarCuerpo(false);
        CambiarAnimacion(Caminar);
    }

    private static Material ConvertirMaterialUrp(Material original)
    {
        if (original == null || original.shader == null ||
            original.shader.name.StartsWith("Universal Render Pipeline"))
            return original;

        if (materialesUrp.TryGetValue(original, out Material convertido))
            return convertido;

        Shader shaderUrp = Shader.Find("Universal Render Pipeline/Lit");
        if (shaderUrp == null)
            return original;

        convertido = new Material(shaderUrp) { name = original.name + " · URP" };
        if (original.HasProperty("_MainTex"))
        {
            convertido.SetTexture("_BaseMap", original.GetTexture("_MainTex"));
            convertido.SetTextureScale("_BaseMap", original.GetTextureScale("_MainTex"));
            convertido.SetTextureOffset("_BaseMap", original.GetTextureOffset("_MainTex"));
        }
        if (original.HasProperty("_Color"))
            convertido.SetColor("_BaseColor", original.GetColor("_Color"));
        if (original.HasProperty("_BumpMap") && original.GetTexture("_BumpMap") != null)
        {
            convertido.SetTexture("_BumpMap", original.GetTexture("_BumpMap"));
            convertido.EnableKeyword("_NORMALMAP");
        }
        if (original.HasProperty("_MetallicGlossMap") && original.GetTexture("_MetallicGlossMap") != null)
        {
            convertido.SetTexture("_MetallicGlossMap", original.GetTexture("_MetallicGlossMap"));
            convertido.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if (original.HasProperty("_Metallic"))
            convertido.SetFloat("_Metallic", original.GetFloat("_Metallic"));
        if (original.HasProperty("_Glossiness"))
            convertido.SetFloat("_Smoothness", original.GetFloat("_Glossiness"));
        if (original.HasProperty("_Cull"))
            convertido.SetFloat("_Cull", original.GetFloat("_Cull"));

        bool recorteAlfa = original.HasProperty("_Mode") && Mathf.Approximately(original.GetFloat("_Mode"), 1f);
        if (recorteAlfa)
        {
            convertido.SetFloat("_AlphaClip", 1f);
            convertido.SetFloat("_Cutoff", original.HasProperty("_Cutoff") ? original.GetFloat("_Cutoff") : 0.5f);
            convertido.EnableKeyword("_ALPHATEST_ON");
            convertido.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }

        materialesUrp.Add(original, convertido);
        return convertido;
    }

    private static void ConfigurarRenderizado(Transform objeto)
    {
        objeto.gameObject.layer = 0;
        objeto.gameObject.SetActive(true);
        for (int i = 0; i < objeto.childCount; i++)
            ConfigurarRenderizado(objeto.GetChild(i));
    }

    private void Update()
    {
        if (!iniciado || muriendo || controladoPorJugador)
            return;

        if (Time.time >= siguienteRevisionPresencia)
        {
            siguienteRevisionPresencia = Time.time + Random.Range(0.4f, 0.8f);
            float distancia = Vector3.ProjectOnPlane(zonaPaseo - PosicionJugador(), Vector3.up).magnitude;
            if (retirado && (!huyendo || regresando) && distancia < 110f && distancia > 14f && !EnVista(zonaPaseo) &&
                !Physics.CheckCapsule(zonaPaseo + Vector3.up * 0.4f, zonaPaseo + Vector3.up * 1.4f,
                    0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                transform.position = zonaPaseo;
                huyendo = false;
                regresando = false;
                siguientePaseo = Time.time;
                MostrarCuerpo(true);
                dialogos?.Reaccionar(DialogosCivil.Evento.Regreso);
                CambiarAnimacion(Caminar);
            }
            else if (!retirado && !EnVista(transform.position) &&
                ((!huyendo && distancia > 140f) ||
                 (huyendo && (regresando ||
                    Vector3.ProjectOnPlane(transform.position - zonaPaseo, Vector3.up).sqrMagnitude > 400f ||
                    Vector3.ProjectOnPlane(transform.position - centroRefugio, Vector3.up).sqrMagnitude < 625f))))
            {
                if (calculoRuta != null)
                {
                    StopCoroutine(calculoRuta);
                    calculoRuta = null;
                }
                audioGrito?.Stop();
                MostrarCuerpo(false);
            }
        }
        if (retirado)
            return;

        if (huyendo)
        {
            ActualizarHuida();
            return;
        }

        if (Time.time >= siguientePaseo || Vector3.ProjectOnPlane(destinoPaseo - transform.position, Vector3.up).sqrMagnitude < 2.25f)
            ElegirDestinoPaseo();

        Vector3 direccion = Vector3.ProjectOnPlane(destinoPaseo - transform.position, Vector3.up).normalized;
        direccion = EsquivarObstaculo(direccion);
        Mover(direccion, velocidadCaminar, Caminar);
    }

    private RigidbodyInterpolation interpolacionAntesDelControl;

    internal void EstablecerControlJugador(bool controlado)
    {
        if (controladoPorJugador == controlado)
            return;

        Rigidbody cuerpo = GetComponent<Rigidbody>();
        if (controlado)
            interpolacionAntesDelControl = cuerpo.interpolation;
        cuerpo.interpolation = controlado ? RigidbodyInterpolation.Interpolate : interpolacionAntesDelControl;
        controladoPorJugador = controlado;
        if (controlado)
            dialogos?.Reaccionar(DialogosCivil.Evento.Control);
        if (calculoRuta != null)
        {
            StopCoroutine(calculoRuta);
            calculoRuta = null;
        }
        camino.Clear();
        caminoNuevo.Clear();
        if (!controlado)
        {
            if (animador != null)
                animador.speed = 1f;
            transform.localScale = escalaOriginal;
            siguientePaseo = Time.time;
            CambiarAnimacion(Caminar);
        }
    }

    private void OnTriggerEnter(Collider contacto) => ComprobarAtropello(contacto);
    private void OnTriggerStay(Collider contacto) => ComprobarAtropello(contacto);

    private void ComprobarAtropello(Collider contacto)
    {
        if (muriendo || retirado || contacto.isTrigger || contacto.attachedRigidbody == null)
            return;

        if (contacto.attachedRigidbody.TryGetComponent(out CarController vehiculo) && vehiculo.VelocidadKmh >= 5f)
            Caer("Base Layer.Fall Flat", 1f, contacto.attachedRigidbody);
    }

    internal void RecibirDisparo() => Caer("Base Layer.Brutal Assassination", 1.2f);

    private void Caer(string estado, float velocidadAnimacionMuerte, Rigidbody vehiculo = null)
    {
        if (!iniciado || muriendo || retirado)
            return;
        muriendo = true;
        if (calculoRuta != null)
        {
            StopCoroutine(calculoRuta);
            calculoRuta = null;
        }
        if (controladoPorJugador)
        {
            PlayerController jugador = FindAnyObjectByType<PlayerController>();
            if (jugador != null && jugador.ZombiControlado == transform)
                jugador.ControlarZombi(null);
        }
        dialogos?.Presencia(false);
        audioGrito?.Stop();
        foreach (Collider colisionador in colisionadores)
            colisionador.enabled = false;
        transform.localScale = escalaOriginal;
        float duracion = 4.94f / velocidadAnimacionMuerte;
        if (animador != null)
        {
            animador.enabled = true;
            animador.speed = velocidadAnimacionMuerte;
            animador.applyRootMotion = false;
            animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (vehiculo == null && animador.isHuman && BuscarSuelo(transform.position, out Vector3 sueloMuerte))
            {
                alturaSueloMuerte = sueloMuerte.y;
                HumanBodyBones[] huesos = {
                    HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                    HumanBodyBones.LeftToes, HumanBodyBones.RightToes,
                    HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
                    HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest,
                    HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
                    HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
                    HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm
                };
                foreach (HumanBodyBones hueso in huesos)
                {
                    Transform apoyo = animador.GetBoneTransform(hueso);
                    if (apoyo != null)
                        apoyosMuerte.Add(apoyo);
                }
                ajustarMuerteAlSuelo = apoyosMuerte.Count > 0;
            }
            int muerte = Animator.StringToHash(estado);
            if (animador.HasState(0, muerte))
            {
                animador.Play(muerte, 0, 0f);
                animador.Update(0f);
                duracion = Mathf.Max(0.1f, animador.GetCurrentAnimatorStateInfo(0).length / velocidadAnimacionMuerte);
            }
        }
        var cadaver = gameObject.AddComponent<Cadaver>();
        if (vehiculo != null)
            cadaver.ActivarFisica(animador, vehiculo);
        cadaver.EsperarCaida(duracion);
    }

    private void LateUpdate()
    {
        if (!muriendo || !ajustarMuerteAlSuelo)
            return;

        // Corrige después de evaluar la pose: también mantiene el cuerpo apoyado al caer.
        float puntoMasBajo = float.PositiveInfinity;
        Transform apoyoMasBajo = null;
        foreach (Transform apoyo in apoyosMuerte)
            if (apoyo != null && apoyo.position.y < puntoMasBajo)
            {
                puntoMasBajo = apoyo.position.y;
                apoyoMasBajo = apoyo;
            }
        if (apoyoMasBajo == null)
            return;
        if (BuscarSuelo(apoyoMasBajo.position, out Vector3 suelo))
            alturaSueloMuerte = suelo.y;
        const float grosorCuerpo = 0.07f;
        transform.position += Vector3.up * (alturaSueloMuerte + grosorCuerpo - puntoMasBajo);
    }

    internal void ActualizarMovimientoControlado(bool moviendose, bool corriendo, bool agachado)
    {
        if (!controladoPorJugador || animador == null)
            return;

        animador.speed = moviendose ? 1f : 0f;
        animador.applyRootMotion = false;
        animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Vector3 escala = escalaOriginal * (agachado ? 0.65f : 1f);
        if (transform.localScale != escala)
            transform.localScale = escala;
        int estado = moviendose ? corriendo ? Correr : Caminar : Reposo;
        if (estadoAnimacion != estado)
        {
            if (estado == Reposo)
                animador.Play(Reposo, 0, 0.8f);
            else
                animador.CrossFadeInFixedTime(estado, 0.08f, 0);
            estadoAnimacion = estado;
        }
    }

    private void ElegirDestinoPaseo()
    {
        siguientePaseo = Time.time + Random.Range(4f, 9f);
        for (int intento = 0; intento < 24; intento++)
        {
            Vector2 desplazamiento = Random.insideUnitCircle * 10f;
            Vector3 candidato = zonaPaseo + new Vector3(desplazamiento.x, 0f, desplazamiento.y);
            if (!BuscarSuelo(candidato, out destinoPaseo))
                continue;

            if (mapa != null && !mapa.TramoLibre(transform.position, destinoPaseo))
                continue;
            bool ocupado = false;
            foreach (PeatonCivil otro in peatones)
                if (otro != null && otro != this && !otro.retirado &&
                    Vector3.ProjectOnPlane(otro.transform.position - destinoPaseo, Vector3.up).sqrMagnitude < 16f)
                {
                    ocupado = true;
                    break;
                }
            if (ocupado)
                continue;
            return;
        }

        destinoPaseo = transform.position;
    }

    private bool BuscarSuelo(Vector3 punto, out Vector3 suelo)
    {
        suelo = default;
        if (!Physics.Raycast(punto + Vector3.up * 20f, Vector3.down, out RaycastHit hit,
            40f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.65f)
            return false;

        if (hit.collider is not TerrainCollider &&
            (calles == null || !hit.collider.transform.IsChildOf(calles)))
            return false;

        suelo = hit.point;
        return true;
    }

    private void IniciarHuida(IReadOnlyList<Vector3> destinos, int indiceRefugio)
    {
        if (calculoRuta != null)
        {
            StopCoroutine(calculoRuta);
            calculoRuta = null;
        }
        huyendo = true;
        regresando = false;
        refugioAnunciado = false;
        dialogos?.Reaccionar(DialogosCivil.Evento.Llegada);
        refugios.Clear();
        for (int i = 0; i < destinos.Count; i++)
            refugios.Add(destinos[i]);
        refugioActual = ElegirMejorRefugio(-1);
        if (refugioActual < 0)
            refugioActual = Mathf.Clamp(indiceRefugio, 0, refugios.Count - 1);
        centroRefugio = refugios[refugioActual];
        zonaSegura = centroRefugio;
        camino.Clear();
        caminoNuevo.Clear();
        puntoRuta = 0;
        siguienteIntentoRuta = 0f;
        comprobarProgresoDesde = Time.time + 3f;
        siguienteComprobacionAmenaza = Time.time + Random.Range(0.1f, 0.7f);
        posicionAnterior = transform.position;
        CambiarAnimacion(Correr);
        if (!retirado && !gritoReproducido && audioGrito != null)
        {
            gritoReproducido = true;
            audioGrito.PlayDelayed(Random.Range(0f, 1.2f));
        }
    }

    private void ActualizarHuida()
    {
        if (!regresando)
            ComprobarAmenazaCercana();
        Vector3 haciaZona = Vector3.ProjectOnPlane(zonaSegura - transform.position, Vector3.up);
        if (haciaZona.sqrMagnitude < 16f)
        {
            if (calculoRuta != null)
            {
                StopCoroutine(calculoRuta);
                calculoRuta = null;
            }
            if (regresando)
            {
                huyendo = false;
                regresando = false;
                camino.Clear();
                caminoNuevo.Clear();
                siguientePaseo = Time.time;
                CambiarAnimacion(Caminar);
                dialogos?.Reaccionar(DialogosCivil.Evento.Regreso);
                return;
            }
            if (!refugioAnunciado)
            {
                refugioAnunciado = true;
                dialogos?.Reaccionar(DialogosCivil.Evento.Refugio);
            }
            ElegirPuntoEnRefugio();
            haciaZona = Vector3.ProjectOnPlane(zonaSegura - transform.position, Vector3.up);
        }

        if (Time.time >= comprobarProgresoDesde)
        {
            if ((transform.position - posicionAnterior).sqrMagnitude < 3f)
            {
                siguienteIntentoRuta = 0f;
                camino.Clear();
                puntoRuta = 0;
            }
            posicionAnterior = transform.position;
            comprobarProgresoDesde = Time.time + 3f;
        }

        if (calculoRuta == null && (camino.Count == 0 || puntoRuta >= camino.Count) && Time.time >= siguienteIntentoRuta)
        {
            siguienteIntentoRuta = Time.time + 2f;
            calculoRuta = StartCoroutine(CalcularRutaHuida());
        }

        while (puntoRuta < camino.Count &&
            Vector3.ProjectOnPlane(camino[puntoRuta] - transform.position, Vector3.up).sqrMagnitude < 4f)
            puntoRuta++;

        Vector3 destino = puntoRuta < camino.Count ? camino[puntoRuta] : zonaSegura;
        if (puntoRuta + 1 < camino.Count && mapa != null && mapa.TramoLibre(transform.position, camino[puntoRuta + 1]))
            destino = camino[++puntoRuta];

        Vector3 direccion = Vector3.ProjectOnPlane(destino - transform.position, Vector3.up).normalized;
        Vector3 escape = regresando ? Vector3.zero : DireccionEscapeZombis(16f);
        if (escape.sqrMagnitude > 0.01f)
        {
            Vector3 desvio = (direccion * 0.65f + escape * 1.35f).normalized;
            if (!DetectarObstaculo(desvio, 1.5f, out _))
                direccion = desvio;
        }
        Mover(EsquivarObstaculo(direccion), regresando ? velocidadCaminar : velocidadHuida,
            regresando ? Caminar : Correr);
    }

    private void ComprobarAmenazaCercana()
    {
        if (Time.time < siguienteComprobacionAmenaza || refugios.Count < 2)
            return;

        siguienteComprobacionAmenaza = Time.time + Random.Range(0.35f, 0.65f);
        int cantidad = Physics.OverlapSphereNonAlloc(transform.position, 18f, amenazasCercanas,
            ~0, QueryTriggerInteraction.Ignore);
        Transform amenaza = null;
        float menorDistancia = float.PositiveInfinity;
        for (int i = 0; i < cantidad; i++)
        {
            VidaZombi vida = amenazasCercanas[i].GetComponentInParent<VidaZombi>();
            if (vida == null)
                continue;

            float distancia = (vida.transform.position - transform.position).sqrMagnitude;
            if (distancia >= menorDistancia)
                continue;
            menorDistancia = distancia;
            amenaza = vida.transform;
        }

        if (amenaza == null)
            return;

        dialogos?.Reaccionar(DialogosCivil.Evento.Peligro);

        int mejorRefugio = ElegirMejorRefugio(refugioActual);

        if (mejorRefugio != refugioActual)
            CambiarRefugio(mejorRefugio);
    }

    private static void ActualizarZombisConocidos()
    {
        if (Time.time < siguienteActualizacionZombis)
            return;
        siguienteActualizacionZombis = Time.time + 0.25f;
        zombisConocidos = FindObjectsByType<VidaZombi>(FindObjectsSortMode.None);
    }

    private int ElegirMejorRefugio(int actual)
    {
        ActualizarZombisConocidos();
        int mejor = refugios.Count > 0 ? 0 : -1;
        float mejorPuntuacion = float.NegativeInfinity;
        for (int i = 0; i < refugios.Count; i++)
        {
            float recorrido = Vector3.ProjectOnPlane(refugios[i] - transform.position, Vector3.up).magnitude;
            float amenazaMinima = 250f;
            for (int z = 0; z < zombisConocidos.Length; z++)
            {
                if (zombisConocidos[z] == null)
                    continue;
                float distancia = Vector3.ProjectOnPlane(
                    refugios[i] - zombisConocidos[z].transform.position, Vector3.up).magnitude;
                amenazaMinima = Mathf.Min(amenazaMinima, distancia);
            }

            float puntuacion = amenazaMinima * 3.2f - recorrido * 0.75f;
            foreach (PeatonCivil otro in peatones)
                if (otro != null && otro != this && otro.huyendo && !otro.regresando &&
                    Vector3.ProjectOnPlane(otro.centroRefugio - refugios[i], Vector3.up).sqrMagnitude < 625f)
                    puntuacion -= 12f;
            if (i == actual)
                puntuacion += 8f;
            if (puntuacion > mejorPuntuacion)
            {
                mejorPuntuacion = puntuacion;
                mejor = i;
            }
        }
        return mejor;
    }

    private Vector3 DireccionEscapeZombis(float radio)
    {
        ActualizarZombisConocidos();
        Vector3 escape = Vector3.zero;
        for (int i = 0; i < zombisConocidos.Length; i++)
        {
            if (zombisConocidos[i] == null)
                continue;
            Vector3 alejamiento = Vector3.ProjectOnPlane(
                transform.position - zombisConocidos[i].transform.position, Vector3.up);
            float distancia = alejamiento.magnitude;
            if (distancia < 0.05f || distancia >= radio)
                continue;
            escape += alejamiento.normalized * (1f - distancia / radio);
        }
        return escape.normalized;
    }

    private void CambiarRefugio(int indice)
    {
        if (calculoRuta != null)
        {
            StopCoroutine(calculoRuta);
            calculoRuta = null;
        }
        refugioActual = indice;
        refugioAnunciado = false;
        centroRefugio = refugios[indice];
        zonaSegura = centroRefugio;
        camino.Clear();
        caminoNuevo.Clear();
        puntoRuta = 0;
        siguienteIntentoRuta = 0f;
        comprobarProgresoDesde = Time.time + 3f;
        posicionAnterior = transform.position;
    }

    private void ElegirPuntoEnRefugio()
    {
        camino.Clear();
        caminoNuevo.Clear();
        puntoRuta = 0;
        siguienteIntentoRuta = Time.time + 0.4f;
        for (int intento = 0; intento < 20; intento++)
        {
            Vector2 desplazamiento = Random.insideUnitCircle.normalized * Random.Range(8f, 20f);
            Vector3 candidato = centroRefugio + new Vector3(desplazamiento.x, 0f, desplazamiento.y);
            if (BuscarSuelo(candidato, out zonaSegura))
                return;
        }

        zonaSegura = centroRefugio + Random.insideUnitSphere * 10f;
        zonaSegura.y = transform.position.y;
    }

    private IEnumerator CalcularRutaHuida()
    {
        yield return mapa.Buscar(transform.position, zonaSegura, null, caminoNuevo);
        camino.Clear();
        camino.AddRange(caminoNuevo);
        caminoNuevo.Clear();
        puntoRuta = 0;
        calculoRuta = null;
    }

    private Vector3 EsquivarObstaculo(Vector3 direccion)
    {
        if (direccion.sqrMagnitude < 0.001f)
            return direccion;

        if (!DetectarObstaculo(direccion, 1.5f, out RaycastHit hit))
            return direccion;

        Vector3 tangente = Vector3.Cross(Vector3.up, hit.normal).normalized;
        if (Vector3.Dot(tangente, direccion) < 0f)
            tangente = -tangente;
        if (!DetectarObstaculo(tangente, 1.3f, out _))
            return tangente;
        if (!DetectarObstaculo(-tangente, 1.3f, out _))
            return -tangente;
        return Vector3.zero;
    }

    private bool DetectarObstaculo(Vector3 direccion, float distancia, out RaycastHit hit)
    {
        const float radio = 0.32f;
        Vector3 baseCapsula = transform.position + Vector3.up * (radio + 0.08f);
        Vector3 cimaCapsula = transform.position + Vector3.up * (1.75f - radio);
        return Physics.CapsuleCast(baseCapsula, cimaCapsula, radio, direccion,
            out hit, distancia, ~0, QueryTriggerInteraction.Ignore);
    }

    private void Mover(Vector3 direccion, float velocidad, int animacion)
    {
        CambiarAnimacion(animacion);
        if (direccion.sqrMagnitude < 0.001f)
            return;

        Quaternion rotacion = Quaternion.LookRotation(direccion, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotacion, 7f * Time.deltaTime);
        float paso = velocidad * Time.deltaTime;
        const float margen = 0.025f;
        if (DetectarObstaculo(direccion, paso + margen, out RaycastHit impacto))
            paso = Mathf.Clamp(impacto.distance - margen, 0f, paso);
        transform.position += direccion * paso;
    }

    private void CambiarAnimacion(int estado)
    {
        if (animador == null || estadoAnimacion == estado)
            return;

        animador.CrossFadeInFixedTime(estado, 0.18f);
        estadoAnimacion = estado;
    }
}
