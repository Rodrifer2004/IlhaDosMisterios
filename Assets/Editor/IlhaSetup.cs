#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Ferramenta de editor da Ilha dos Cristais.
// 1) Troca os detalhes (grama e plantas) do terreno pelas versoes leves (material URP/Lit, sem sombra).
// 2) Gera a build do Windows em Builds/v2.
// Roda sozinha uma vez, quando o Unity compila este arquivo (os arquivos .flag na pasta do projeto
// impedem que rode de novo). Tambem fica disponivel no menu "Ilha".
// O resultado de cada passo e escrito em ilha_setup_status.txt, na pasta do projeto.
public static class IlhaSetup
{
    private const string ArquivoStatus = "ilha_setup_status.txt";
    private const string FlagVegetacao = "ilha_setup_vegetacao.flag";
    private const string FlagBuild = "ilha_setup_build.flag";
    private const string CaminhoTerreno = "Assets/New Terrain.asset";
    private const string PastaIlha = "Assets/Ilha/";
    private const string PastaBuild = "Builds/v2";

    private static void Log(string mensagem)
    {
        File.AppendAllText(ArquivoStatus, DateTime.Now.ToString("HH:mm:ss") + "  " + mensagem + "\n");
    }

    [InitializeOnLoadMethod]
    private static void AoCarregar()
    {
        EditorApplication.delayCall += ExecutarUmaVez;
    }

    private static void ExecutarUmaVez()
    {
        try
        {
            if (!File.Exists(FlagVegetacao))
            {
                File.WriteAllText(FlagVegetacao, "iniciado");
                bool ok = AplicarVegetacaoLeve();
                File.WriteAllText(FlagVegetacao, ok ? "ok" : "falhou");
            }

            if (File.Exists(FlagVegetacao) && File.ReadAllText(FlagVegetacao) == "ok" && !File.Exists(FlagBuild))
            {
                File.WriteAllText(FlagBuild, "iniciado");
                bool ok = GerarBuild();
                File.WriteAllText(FlagBuild, ok ? "ok" : "falhou");
            }
        }
        catch (Exception erro)
        {
            Log("ERRO inesperado: " + erro);
        }
    }

    [MenuItem("Ilha/Aplicar vegetacao leve")]
    public static void MenuVegetacao()
    {
        Log("Menu: aplicar vegetacao leve");
        AplicarVegetacaoLeve();
    }

    [MenuItem("Ilha/Gerar build v2")]
    public static void MenuBuild()
    {
        Log("Menu: gerar build v2");
        GerarBuild();
    }

    private static GameObject CarregarPrefab(string nome)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(PastaIlha + nome + ".prefab");
    }

    private static bool AplicarVegetacaoLeve()
    {
        // Garante que os materiais e prefabs novos de Assets/Ilha ja foram importados.
        AssetDatabase.Refresh();

        TerrainData terreno = AssetDatabase.LoadAssetAtPath<TerrainData>(CaminhoTerreno);
        if (terreno == null)
        {
            Log("ERRO: nao achei " + CaminhoTerreno);
            return false;
        }

        string[] tipos = { "Grass_A", "Grass_B", "Fern_A", "Plant_B", "Bush_A" };
        Dictionary<string, GameObject> leves = new Dictionary<string, GameObject>();
        foreach (string tipo in tipos)
        {
            GameObject prefab = CarregarPrefab(tipo + "_Leve");
            if (prefab == null)
            {
                Log("ERRO: prefab " + PastaIlha + tipo + "_Leve.prefab ainda nao foi importado");
                File.Delete(FlagVegetacao);
                return false;
            }
            leves[tipo] = prefab;
        }

        DetailPrototype[] antigos = terreno.detailPrototypes;
        Log("Prototipos de detalhe atuais: " + antigos.Length);
        for (int i = 0; i < antigos.Length; i++)
        {
            Log("  [" + i + "] " + (antigos[i].prototype != null ? antigos[i].prototype.name : "(textura)"));
        }

        int indiceGrassA = -1;
        for (int i = 0; i < antigos.Length; i++)
        {
            GameObject go = antigos[i].prototype;
            if (go == null) continue;
            if (go.name == "Grass_A_Leve" && AssetDatabase.GetAssetPath(go).StartsWith(PastaIlha))
            {
                Log("Vegetacao leve ja aplicada; nada a fazer.");
                return true;
            }
            if (go.name == "Grass_A") indiceGrassA = i;
        }

        if (indiceGrassA < 0)
        {
            Log("ERRO: nao existe o prototipo Grass_A no terreno; nada foi alterado.");
            return false;
        }

        int largura = terreno.detailWidth;
        int altura = terreno.detailHeight;

        // Guarda as camadas pintadas antes de mexer na lista de prototipos.
        List<int[,]> camadas = new List<int[,]>();
        for (int i = 0; i < antigos.Length; i++)
        {
            camadas.Add(terreno.GetDetailLayer(0, 0, largura, altura, i));
        }

        List<DetailPrototype> novos = new List<DetailPrototype>();
        for (int i = 0; i < antigos.Length; i++)
        {
            DetailPrototype copia = new DetailPrototype(antigos[i]);
            GameObject go = antigos[i].prototype;
            if (go != null && leves.ContainsKey(go.name))
            {
                copia.prototype = leves[go.name];
                copia.usePrototypeMesh = true;
                copia.useInstancing = true;
            }
            novos.Add(copia);
        }

        // Tipos que ainda nao existem no terreno entram no final da lista, com o mesmo tamanho da grama.
        Dictionary<string, int> indicePorTipo = new Dictionary<string, int>();
        for (int i = 0; i < novos.Count; i++)
        {
            if (novos[i].prototype != null) indicePorTipo[novos[i].prototype.name.Replace("_Leve", "")] = i;
        }

        foreach (string tipo in tipos)
        {
            if (indicePorTipo.ContainsKey(tipo)) continue;
            DetailPrototype copia = new DetailPrototype(antigos[indiceGrassA]);
            copia.prototype = leves[tipo];
            copia.usePrototypeMesh = true;
            copia.useInstancing = true;
            novos.Add(copia);
            camadas.Add(new int[altura, largura]);
            indicePorTipo[tipo] = novos.Count - 1;
        }

        // Distribui as celulas onde ja havia grama entre os tipos de planta (sem aumentar o total de instancias).
        System.Random sorteio = new System.Random(20261209);
        int[,] baseGrama = camadas[indiceGrassA];
        int manteve = 0, grassB = 0, samambaia = 0, planta = 0, arbusto = 0, removidas = 0;
        for (int y = 0; y < altura; y++)
        {
            for (int x = 0; x < largura; x++)
            {
                int valor = baseGrama[y, x];
                if (valor <= 0) continue;

                double r = sorteio.NextDouble();
                string destino;
                if (r < 0.55) { destino = "Grass_A"; manteve++; }
                else if (r < 0.75) { destino = "Grass_B"; grassB++; }
                else if (r < 0.85) { destino = "Fern_A"; samambaia++; }
                else if (r < 0.92) { destino = "Plant_B"; planta++; }
                else if (r < 0.96) { destino = "Bush_A"; arbusto++; }
                else { destino = null; removidas++; }

                if (destino != "Grass_A")
                {
                    baseGrama[y, x] = 0;
                    if (destino != null) camadas[indicePorTipo[destino]][y, x] = valor;
                }
            }
        }

        terreno.detailPrototypes = novos.ToArray();
        for (int i = 0; i < novos.Count; i++)
        {
            terreno.SetDetailLayer(0, 0, i, camadas[i]);
        }

        EditorUtility.SetDirty(terreno);
        AssetDatabase.SaveAssets();

        Log("Vegetacao leve aplicada. Celulas: Grass_A " + manteve + ", Grass_B " + grassB + ", Fern_A " + samambaia +
            ", Plant_B " + planta + ", Bush_A " + arbusto + ", removidas " + removidas);
        return true;
    }

    private static bool GerarBuild()
    {
        string[] cenas = EditorBuildSettings.scenes.Where(c => c.enabled).Select(c => c.path).ToArray();
        if (cenas.Length == 0) cenas = new[] { "Assets/Scenes/Ilha.unity" };
        Log("Iniciando build. Cenas: " + string.Join(", ", cenas));

        Directory.CreateDirectory(PastaBuild);
        BuildPlayerOptions opcoes = new BuildPlayerOptions
        {
            scenes = cenas,
            locationPathName = PastaBuild + "/IlhaDosMisterios.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport relatorio = BuildPipeline.BuildPlayer(opcoes);
        BuildSummary resumo = relatorio.summary;
        Log("Build terminou: " + resumo.result + ", " + resumo.totalTime.TotalSeconds.ToString("0") + " s, erros " +
            resumo.totalErrors + ", avisos " + resumo.totalWarnings);
        return resumo.result == BuildResult.Succeeded;
    }
}
#endif
