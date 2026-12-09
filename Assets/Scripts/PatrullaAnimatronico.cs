using UnityEngine;

public class PatrullaAnimatronico : MonoBehaviour
{
    [Header("Movimiento")]
    public float velocidad = 2.0f;
    public float velocidadGiro = 180f;

    [Header("Detección de paredes")]
    public float distanciaDeteccion = 1.5f;
    public float alturaOjos = 1.0f;

    private bool girando = false;
    private Quaternion rotacionObjetivo;

    void Update()
    {
        if (girando)
        {
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                rotacionObjetivo,
                velocidadGiro * Time.deltaTime
            );

            if (Quaternion.Angle(transform.rotation, rotacionObjetivo) < 1f)
            {
                transform.rotation = rotacionObjetivo;
                girando = false;
            }
            return;
        }

        Vector3 origen = transform.position + Vector3.up * alturaOjos;

        // Si detecta una pared al frente, elige girar hacia el lado más despejado
        if (Physics.Raycast(origen, transform.forward, distanciaDeteccion))
        {
            ElegirNuevoRumbo(origen);
        }
        else
        {
            transform.position += transform.forward * velocidad * Time.deltaTime;
        }
    }

    void ElegirNuevoRumbo(Vector3 origen)
    {
        bool paredIzquierda = Physics.Raycast(origen, -transform.right, distanciaDeteccion * 1.2f);
        bool paredDerecha = Physics.Raycast(origen, transform.right, distanciaDeteccion * 1.2f);

        float anguloGiro;

        if (!paredIzquierda && !paredDerecha)
        {
            // Ambos lados libres: elige izquierda (-90) o derecha (90) al azar
            anguloGiro = Random.value > 0.5f ? 90f : -90f;
        }
        else if (!paredIzquierda)
        {
            anguloGiro = -90f; // Gira a la izquierda
        }
        else if (!paredDerecha)
        {
            anguloGiro = 90f; // Gira a la derecha
        }
        else
        {
            anguloGiro = 180f; // Callejón sin salida: media vuelta
        }

        rotacionObjetivo = Quaternion.Euler(0f, transform.eulerAngles.y + anguloGiro, 0f);
        girando = true;
    }

    // Dibuja los rayos en la vista Scene para que ajustes distancias fácilmente
    void OnDrawGizmosSelected()
    {
        Vector3 origen = transform.position + Vector3.up * alturaOjos;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(origen, origen + transform.forward * distanciaDeteccion);
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origen, origen - transform.right * (distanciaDeteccion * 1.2f));
        Gizmos.DrawLine(origen, origen + transform.right * (distanciaDeteccion * 1.2f));
    }
}