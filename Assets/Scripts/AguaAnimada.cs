using UnityEngine;
// Faz a superfície da água "andar", deslizando a textura de relevo (Normal Map) do material.
[RequireComponent(typeof(Renderer))]
public class AguaAnimada : MonoBehaviour
{
    [SerializeField] private Vector2 velocidade = new Vector2(0.01f, 0.005f);
    private Material material;
    private void Start()
    {
        material = GetComponent<Renderer>().material;
    }
    private void Update()
    {
        // "_BumpMap" é o nome interno do Normal Map no material URP/Lit.
        material.SetTextureOffset("_BumpMap", velocidade * Time.time);
    }
}