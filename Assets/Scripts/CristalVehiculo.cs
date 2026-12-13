using UnityEngine;

public class CristalVehiculo : MonoBehaviour
{
    private MeshRenderer panel;
    private BoxCollider zona;
    private int impactos;
    private AudioClip sonidoRotura;

    internal void Preparar(MeshFilter filtro, AudioClip sonido)
    {
        sonidoRotura = sonido;
        panel = GetComponent<MeshRenderer>();
        zona = gameObject.AddComponent<BoxCollider>();
        zona.isTrigger = true;
        zona.center = filtro.sharedMesh.bounds.center;
        zona.size = Vector3.Max(filtro.sharedMesh.bounds.size, Vector3.one * 0.02f);
    }

    internal bool Intersecta(Ray rayo, float distancia) =>
        zona.enabled && zona.Raycast(rayo, out _, distancia);

    internal void Golpear()
    {
        if (!zona.enabled)
            return;

        impactos++;
        if (impactos >= 4)
        {
            if (sonidoRotura != null)
                AudioSource.PlayClipAtPoint(sonidoRotura, panel.bounds.center);
            panel.enabled = false;
            zona.enabled = false;
            return;
        }

        // Cada golpe empaña más el cristal antes de romperlo.
        var propiedades = new MaterialPropertyBlock();
        panel.GetPropertyBlock(propiedades);
        Color color = Color.Lerp(new Color(0.45f, 0.58f, 0.65f, 0.45f),
            new Color(0.9f, 0.94f, 0.96f, 0.92f), (impactos - 1) / 2f);
        propiedades.SetColor("_BaseColor", color);
        propiedades.SetColor("_Color", color);
        panel.SetPropertyBlock(propiedades);
    }
}
