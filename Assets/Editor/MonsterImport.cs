using UnityEditor;

// Quaternius monster models (Assets/Resources/Monsters) are imported with legacy animation, so the game can
// play their clips by name through the Animation component without an Animator Controller per monster.
public sealed class MonsterImport : AssetPostprocessor
{
    private const string Folder = "Assets/Resources/Monsters/";

    public override uint GetVersion() => 1;

    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder))
            return;
        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Legacy;
        importer.importAnimation = true;
        importer.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
    }
}
