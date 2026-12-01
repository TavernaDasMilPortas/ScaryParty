using UnityEditor;
namespace ScaryParty.Combat.Monsters.Editor
{
    public sealed class EnemyArenaModelImporter : AssetPostprocessor
    {
        private bool IsArenaModel => assetPath.StartsWith("Assets/Piaaria/EnemyArena/Models/") && assetPath.EndsWith(".fbx");
        private void OnPreprocessModel()
        {
            if (!IsArenaModel) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false; importer.importLights = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
        private void OnPreprocessAnimation()
        {
            if (!IsArenaModel) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                string name = clip.takeName;
                int pipe = name.LastIndexOf('|'); if (pipe >= 0) name = name.Substring(pipe + 1);
                clip.name = name;
                clip.loopTime = name == "Idle" || name == "Walk" || name == "Run" || name == "SitIdle";
                clip.loopPose = clip.loopTime;
                clip.keepOriginalOrientation = true; clip.keepOriginalPositionXZ = true; clip.keepOriginalPositionY = true;
                clip.lockRootRotation = true; clip.lockRootPositionXZ = true; clip.lockRootHeightY = true;
            }
            importer.clipAnimations = clips;
        }
    }
}
