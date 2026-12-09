using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class PatrullaNavMesh : MonoBehaviour
{
    public Transform[] puntosPatrulla;
    public float distanciaLlegada = 0.8f;

    private NavMeshAgent agent;
    private int indiceActual = 0;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        IrAlSiguientePunto();
    }

    void Update()
    {
        if (puntosPatrulla == null || puntosPatrulla.Length == 0) return;

        if (!agent.pathPending && agent.remainingDistance <= distanciaLlegada)
        {
            indiceActual = (indiceActual + 1) % puntosPatrulla.Length;
            IrAlSiguientePunto();
        }
    }

    void IrAlSiguientePunto()
    {
        agent.SetDestination(puntosPatrulla[indiceActual].position);
    }
}