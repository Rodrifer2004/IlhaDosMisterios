using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Mostra o FPS atual no canto inferior esquerdo. Comeca escondido: a tecla F1 liga/desliga.
// Serve para medir o desempenho da build nos PCs do laboratório (meta: >= 30 FPS).
// Funciona com o Input System novo (Starter Assets) e com o Input Manager antigo.
public class ContadorFPS : MonoBehaviour
{
    [SerializeField] private float intervaloAtualizacao = 0.5f;

    // Os primeiros segundos (carregamento da cena) sao ignorados no calculo do minimo.
    private const float SegundosDeAquecimento = 5f;

    private bool visivel = false;
    private float tempoTotal;
    private float acumulado;
    private int quadros;
    private float fpsAtual;
    private float fpsMinimo = -1f;
    private GUIStyle estilo;

    private void Update()
    {
        if (TeclaAlternarPressionada())
        {
            visivel = !visivel;
        }

        tempoTotal += Time.unscaledDeltaTime;
        acumulado += Time.unscaledDeltaTime;
        quadros++;

        if (acumulado >= intervaloAtualizacao)
        {
            fpsAtual = quadros / acumulado;
            if (tempoTotal > SegundosDeAquecimento && (fpsMinimo < 0f || fpsAtual < fpsMinimo))
            {
                fpsMinimo = fpsAtual;
            }
            acumulado = 0f;
            quadros = 0;
        }
    }

    private static bool TeclaAlternarPressionada()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.F1);
#else
        return false;
#endif
    }

    private void OnGUI()
    {
        if (!visivel)
        {
            return;
        }

        if (estilo == null)
        {
            estilo = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            estilo.normal.textColor = Color.white;
        }

        GUI.Label(new Rect(10, Screen.height - 50, 420, 40),
            $"FPS: {fpsAtual:0}  (min: {Mathf.Max(fpsMinimo, 0f):0})", estilo);
    }
}
