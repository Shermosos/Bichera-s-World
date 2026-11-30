using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
internal static class InicioJuego
{
    private const string GuidMenuPrincipal = "390a4b9df98ca5a46bcf3dab8781fa92";

    static InicioJuego()
    {
        EditorApplication.delayCall += ConfigurarEscenaDeInicio;
    }

    private static void ConfigurarEscenaDeInicio()
    {
        string ruta = AssetDatabase.GUIDToAssetPath(GuidMenuPrincipal);
        SceneAsset menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(ruta);
        if (menu != null && EditorSceneManager.playModeStartScene != menu)
            EditorSceneManager.playModeStartScene = menu;
    }
}
