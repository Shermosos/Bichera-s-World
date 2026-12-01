using UnityEngine;
using UnityEngine.UI;

public sealed class Minimapa : MonoBehaviour
{
    [SerializeField] private PlayerController jugador;
    [SerializeField] private Camera camaraJugador;
    [SerializeField] private RectTransform plano;
    [SerializeField] private RectTransform marcador;
    [SerializeField] private Rect limites;

    private Texture2D texturaPunto;
    private RawImage ultimaZombi;
    private GestorEnemigos gestor;

    private void Start()
    {
        if (plano == null || marcador == null)
            return;

        const int tamano = 12;
        var pixeles = new Color32[tamano * tamano];
        for (int y = 0; y < tamano; ++y)
        for (int x = 0; x < tamano; ++x)
        {
            float distancia = Vector2.Distance(new Vector2(x, y), new Vector2(5.5f, 5.5f));
            if (distancia <= 5.5f)
                pixeles[y * tamano + x] = distancia <= 4.3f
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(30, 30, 30, 255);
        }
        texturaPunto = new Texture2D(tamano, tamano, TextureFormat.RGBA32, false);
        texturaPunto.wrapMode = TextureWrapMode.Clamp;
        texturaPunto.SetPixels32(pixeles);
        texturaPunto.Apply(false, true);

        foreach (CajaMunicion caja in CajaMunicion.Cajas)
        {
            RawImage punto = CrearPunto("Munición · " + caja.name, new Color32(255, 215, 54, 255), 7f);
            SituarPunto(punto, caja.transform.position);
        }

        ultimaZombi = CrearPunto("Última zombi chica", new Color32(255, 65, 65, 255), 9f);
        ultimaZombi.enabled = false;
        gestor = jugador != null ? jugador.GetComponent<GestorEnemigos>() : null;
    }

    private RawImage CrearPunto(string nombre, Color color, float tamano)
    {
        var punto = new GameObject(nombre, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        punto.gameObject.layer = plano.gameObject.layer;
        punto.rectTransform.SetParent(plano, false);
        punto.rectTransform.anchoredPosition = Vector2.zero;
        punto.rectTransform.sizeDelta = Vector2.one * tamano;
        punto.rectTransform.SetSiblingIndex(marcador.GetSiblingIndex());
        punto.texture = texturaPunto;
        punto.color = color;
        punto.raycastTarget = false;
        return punto;
    }

    private void SituarPunto(RawImage punto, Vector3 posicion)
    {
        Vector2 ancla = Normalizar(posicion);
        punto.rectTransform.anchorMin = punto.rectTransform.anchorMax = ancla;
        punto.rectTransform.anchoredPosition = Vector2.zero;
    }

    private Vector2 Normalizar(Vector3 posicion) => new Vector2(
        Mathf.InverseLerp(limites.xMin, limites.xMax, posicion.x),
        Mathf.InverseLerp(limites.yMin, limites.yMax, posicion.z));

    private void LateUpdate()
    {
        if (jugador == null || plano == null || marcador == null)
            return;

        if (ultimaZombi != null)
        {
            Transform objetivoRojo = gestor != null ? gestor.UltimaZombiDeRonda : null;
            ultimaZombi.enabled = objetivoRojo != null;
            if (objetivoRojo != null)
                SituarPunto(ultimaZombi, objetivoRojo.position);
        }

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
        if (texturaPunto != null)
            Destroy(texturaPunto);
    }
}
