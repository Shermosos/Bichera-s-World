using UnityEngine;
using UnityEngine.UI;

public sealed class VidaZombi : MonoBehaviour
{
    private const int VidaMaxima = 2;

    private int vida = VidaMaxima;
    private GestorEnemigos gestor;
    private Camera camara;
    private RectTransform barra;
    private Image relleno;

    internal void Inicializar(GestorEnemigos dueño, float altura)
    {
        gestor = dueño;
        camara = Camera.main;
        var lienzo = new GameObject("Vida del zombi", typeof(RectTransform), typeof(Canvas));
        lienzo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        barra = lienzo.GetComponent<RectTransform>();
        barra.sizeDelta = new Vector2(100f, 14f);
        barra.position = transform.position + Vector3.up * (altura + 0.18f);
        barra.localScale = Vector3.one * 0.008f;
        barra.SetParent(transform, true);

        CrearImagen("Fondo", barra, new Color32(24, 21, 21, 245));
        var interior = new GameObject("Interior", typeof(RectTransform)).GetComponent<RectTransform>();
        interior.SetParent(barra, false);
        interior.anchorMin = Vector2.zero;
        interior.anchorMax = Vector2.one;
        interior.offsetMin = new Vector2(3f, 3f);
        interior.offsetMax = new Vector2(-3f, -3f);
        relleno = CrearImagen("Vida restante", interior, new Color32(113, 227, 120, 255));
        ActualizarOrientacion();
    }

    internal void RecibirDisparo()
    {
        if (vida == 0)
            return;

        vida--;
        relleno.rectTransform.anchorMax = new Vector2((float)vida / VidaMaxima, 1f);
        relleno.color = new Color32(255, 176, 55, 255);
        if (vida > 0)
            return;

        if (gestor != null && gestor.Eliminar(transform))
            return;

        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        ActualizarOrientacion();
    }

    private void ActualizarOrientacion()
    {
        if (camara == null)
            camara = Camera.main;
        if (barra != null && camara != null)
            barra.rotation = camara.transform.rotation;
    }

    private static Image CrearImagen(string nombre, Transform padre, Color color)
    {
        var imagen = new GameObject(nombre, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        imagen.rectTransform.SetParent(padre, false);
        imagen.rectTransform.anchorMin = Vector2.zero;
        imagen.rectTransform.anchorMax = Vector2.one;
        imagen.rectTransform.offsetMin = Vector2.zero;
        imagen.rectTransform.offsetMax = Vector2.zero;
        imagen.color = color;
        imagen.raycastTarget = false;
        return imagen;
    }
}
