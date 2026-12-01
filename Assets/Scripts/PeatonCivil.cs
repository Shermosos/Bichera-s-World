using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class PeatonCivil : MonoBehaviour
{
    private static readonly List<PeatonCivil> peatones = new();
    private static readonly Dictionary<Material, Material> materialesUrp = new();
    private static readonly int Caminar = Animator.StringToHash("Base Layer.Walking Left Turn");
    private static readonly int Correr = Animator.StringToHash("Base Layer.Fast Run");

    private readonly List<Vector3> camino = new();
    private readonly List<Vector3> caminoNuevo = new();
    private Animator animador;
    private AudioSource audioGrito;
    private RutaCamioneta mapa;
    private Transform calles;
    private Coroutine calculoRuta;
    private Vector3 destinoPaseo;
    private Vector3 zonaSegura;
    private Vector3 centroRefugio;
    private float velocidadCaminar = 1.45f;
    private float velocidadHuida = 8f;
    private float siguientePaseo;
    private float siguienteIntentoRuta;
    private float comprobarProgresoDesde;
    private Vector3 posicionAnterior;
    private int puntoRuta;
    private int estadoAnimacion;
    private bool iniciado;
    private bool huyendo;
    private bool gritoReproducido;

    private void OnEnable() => peatones.Add(this);

    private void OnDisable()
    {
        peatones.Remove(this);
        if (calculoRuta != null)
            StopCoroutine(calculoRuta);
    }

    internal static void Evacuar(Vector3 destino)
    {
        foreach (PeatonCivil peaton in peatones)
            if (peaton != null)
                peaton.IniciarHuida(destino);
    }

    internal void Inicializar(RuntimeAnimatorController controlador, bool esMujer,
        AudioClip gritoMujer, AudioClip gritoHombre)
    {
        transform.localScale *= Random.Range(0.94f, 1.08f);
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
        iniciado = true;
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
        if (!iniciado)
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

    private void ElegirDestinoPaseo()
    {
        siguientePaseo = Time.time + Random.Range(4f, 9f);
        for (int intento = 0; intento < 24; intento++)
        {
            Vector2 desplazamiento = Random.insideUnitCircle * Random.Range(7f, 17f);
            Vector3 candidato = transform.position + new Vector3(desplazamiento.x, 0f, desplazamiento.y);
            if (!BuscarSuelo(candidato, out destinoPaseo))
                continue;

            if (mapa != null && !mapa.TramoLibre(transform.position, destinoPaseo))
                continue;
            return;
        }

        destinoPaseo = transform.position + transform.forward * 6f;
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

    private void IniciarHuida(Vector3 destino)
    {
        if (calculoRuta != null)
        {
            StopCoroutine(calculoRuta);
            calculoRuta = null;
        }
        huyendo = true;
        centroRefugio = destino;
        zonaSegura = destino;
        camino.Clear();
        caminoNuevo.Clear();
        puntoRuta = 0;
        siguienteIntentoRuta = 0f;
        comprobarProgresoDesde = Time.time + 3f;
        posicionAnterior = transform.position;
        CambiarAnimacion(Correr);
        if (!gritoReproducido && audioGrito != null)
        {
            gritoReproducido = true;
            audioGrito.PlayDelayed(Random.Range(0f, 1.2f));
        }
    }

    private void ActualizarHuida()
    {
        Vector3 haciaZona = Vector3.ProjectOnPlane(zonaSegura - transform.position, Vector3.up);
        if (haciaZona.sqrMagnitude < 16f)
        {
            if (calculoRuta != null)
            {
                StopCoroutine(calculoRuta);
                calculoRuta = null;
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
        Mover(EsquivarObstaculo(direccion), velocidadHuida, Correr);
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

        Vector3 origen = transform.position + Vector3.up * 0.75f;
        if (!Physics.SphereCast(origen, 0.3f, direccion, out RaycastHit hit,
            1.5f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform))
            return direccion;

        Vector3 tangenteIzquierda = Vector3.Cross(Vector3.up, hit.normal).normalized;
        Vector3 tangenteDerecha = -tangenteIzquierda;
        bool izquierdaLibre = !Physics.SphereCast(origen, 0.3f, tangenteIzquierda,
            out _, 1.3f, ~0, QueryTriggerInteraction.Ignore);
        bool derechaLibre = !Physics.SphereCast(origen, 0.3f, tangenteDerecha,
            out _, 1.3f, ~0, QueryTriggerInteraction.Ignore);
        Vector3 tangente = izquierdaLibre && !derechaLibre ? tangenteIzquierda
            : derechaLibre && !izquierdaLibre ? tangenteDerecha
            : Vector3.Dot(tangenteIzquierda, direccion) > Vector3.Dot(tangenteDerecha, direccion)
                ? tangenteIzquierda : tangenteDerecha;
        return (direccion * 0.25f + tangente).normalized;
    }

    private void Mover(Vector3 direccion, float velocidad, int animacion)
    {
        CambiarAnimacion(animacion);
        if (direccion.sqrMagnitude < 0.001f)
            return;

        Quaternion rotacion = Quaternion.LookRotation(direccion, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotacion, 7f * Time.deltaTime);
        transform.position += direccion * (velocidad * Time.deltaTime);
    }

    private void CambiarAnimacion(int estado)
    {
        if (animador == null || estadoAnimacion == estado)
            return;

        animador.CrossFadeInFixedTime(estado, 0.18f);
        estadoAnimacion = estado;
    }
}
