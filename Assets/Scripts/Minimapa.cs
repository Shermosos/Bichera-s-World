using UnityEngine;
using UnityEngine.UI;

public sealed class Minimapa : MonoBehaviour
{
    [SerializeField] private PlayerController jugador;
    [SerializeField] private Camera camaraJugador;
    [SerializeField] private RectTransform plano;
    [SerializeField] private RectTransform marcador;
    [SerializeField] private Rect limites;

    private Texture2D puntoAmarillo;

    private void Start()
    {
        if (plano == null || marcador == null || CajaMunicion.Cajas.Count == 0)
            return;

        const int tamano = 12;
        var pixeles = new Color32[tamano * tamano];
        for (int y = 0; y < tamano; ++y)
        for (int x = 0; x < tamano; ++x)
        {
            float distancia = Vector2.Distance(new Vector2(x, y), new Vector2(5.5f, 5.5f));
            if (distancia <= 5.5f)
                pixeles[y * tamano + x] = distancia <= 4.3f
                    ? new Color32(255, 215, 54, 255)
                    : new Color32(34, 29, 12, 255);
        }
        puntoAmarillo = new Texture2D(tamano, tamano, TextureFormat.RGBA32, false);
        puntoAmarillo.wrapMode = TextureWrapMode.Clamp;
        puntoAmarillo.SetPixels32(pixeles);
        puntoAmarillo.Apply(false, true);

        foreach (CajaMunicion caja in CajaMunicion.Cajas)
        {
            var punto = new GameObject("Munición · " + caja.name, typeof(RectTransform), typeof(RawImage))
                .GetComponent<RawImage>();
            punto.gameObject.layer = plano.gameObject.layer;
            punto.rectTransform.SetParent(plano, false);
            punto.rectTransform.anchorMin = punto.rectTransform.anchorMax = Normalizar(caja.transform.position);
            punto.rectTransform.anchoredPosition = Vector2.zero;
            punto.rectTransform.sizeDelta = new Vector2(7f, 7f);
            punto.rectTransform.SetSiblingIndex(marcador.GetSiblingIndex());
            punto.texture = puntoAmarillo;
            punto.raycastTarget = false;
        }
    }

    private Vector2 Normalizar(Vector3 posicion) => new Vector2(
        Mathf.InverseLerp(limites.xMin, limites.xMax, posicion.x),
        Mathf.InverseLerp(limites.yMin, limites.yMax, posicion.z));

    private void LateUpdate()
    {
        if (jugador == null || plano == null || marcador == null)
            return;

        Transform objetivo = jugador.ZombiControlado != null ? jugador.ZombiControlado : jugador.transform;
        Vector2 normalizada = Normalizar(objetivo.position);
        Vector2 posicionPlano = Vector2.Scale(normalizada - Vector2.one * 0.5f, plano.rect.size);
        Vector2 margen = Vector2.Max(plano.rect.size * 0.5f - Vector2.one * 9f, Vector2.zero);
        marcador.anchoredPosition = new Vector2(
            Mathf.Clamp(posicionPlano.x, -margen.x, margen.x),
            Mathf.Clamp(posicionPlano.y, -margen.y, margen.y));

        Vector3 rumbo = camaraJugador != null ? camaraJugador.transform.forward : objetivo.forward;
        if (rumbo.x * rumbo.x + rumbo.z * rumbo.z > 0.001f)
            marcador.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(rumbo.x, rumbo.z) * Mathf.Rad2Deg);
    }
    private void OnDestroy()
    {
        if (puntoAmarillo != null)
            Destroy(puntoAmarillo);
    }
}
