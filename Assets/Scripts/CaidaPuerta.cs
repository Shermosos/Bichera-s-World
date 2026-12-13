using UnityEngine;

public class CaidaPuerta : MonoBehaviour
{
    internal AudioClip sonido;

    private void OnCollisionEnter(Collision choque)
    {
        if (sonido == null || choque.collider.GetComponentInParent<CarController>() != null)
            return;

        for (int i = 0; i < choque.contactCount; i++)
        {
            ContactPoint contacto = choque.GetContact(i);
            if (contacto.normal.y < 0.5f)
                continue;

            AudioSource.PlayClipAtPoint(sonido, contacto.point);
            Destroy(this);
            return;
        }
    }
}
