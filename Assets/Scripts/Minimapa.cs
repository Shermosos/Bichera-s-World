using UnityEngine;

public sealed class Minimapa : MonoBehaviour
{
    [SerializeField] private PlayerController jugador;
    [SerializeField] private Camera camaraJugador;
    [SerializeField] private RectTransform plano;
    [SerializeField] private RectTransform marcador;
    [SerializeField] private Rect limites;

    private void LateUpdate()
    {
        if (jugador == null || plano == null || marcador == null)
            return;

        Transform objetivo = jugador.ZombiControlado != null ? jugador.ZombiControlado : jugador.transform;
        Vector3 posicion = objetivo.position;
        Vector2 normalizada = new Vector2(
            Mathf.InverseLerp(limites.xMin, limites.xMax, posicion.x),
            Mathf.InverseLerp(limites.yMin, limites.yMax, posicion.z));
        Vector2 posicionPlano = Vector2.Scale(normalizada - Vector2.one * 0.5f, plano.rect.size);
        Vector2 margen = Vector2.Max(plano.rect.size * 0.5f - Vector2.one * 9f, Vector2.zero);
        marcador.anchoredPosition = new Vector2(
            Mathf.Clamp(posicionPlano.x, -margen.x, margen.x),
            Mathf.Clamp(posicionPlano.y, -margen.y, margen.y));

        Vector3 rumbo = camaraJugador != null ? camaraJugador.transform.forward : objetivo.forward;
        if (rumbo.x * rumbo.x + rumbo.z * rumbo.z > 0.001f)
            marcador.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(rumbo.x, rumbo.z) * Mathf.Rad2Deg);
    }
}
