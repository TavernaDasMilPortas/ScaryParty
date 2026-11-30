using ScaryParty.Lighting;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.VisualStyles.Editor
{
    public sealed class ProceduralSkyStudio : EditorWindow
    {
        private const string ProfilePath="Assets/Piaaria/Resources/ProceduralSkyProfile.asset";
        private ProceduralSkyProfile profile;
        private UnityEditor.Editor inspector;
        private Vector2 scroll;
        [MenuItem("Tools/Scary Party/Wizards/Visuals/Procedural Sky Studio")]
        public static void Open() { GetWindow<ProceduralSkyStudio>("Sky Studio"); }
        private void OnEnable() { profile=AssetDatabase.LoadAssetAtPath<ProceduralSkyProfile>(ProfilePath); }
        private void OnDisable() { if(inspector!=null) DestroyImmediate(inspector); }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("P.I.A.R.I.A. / Procedural Sky",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("100% shader. Edit the default profile, then use Play Mode to preview the real city with outlines.",MessageType.Info);
            profile=(ProceduralSkyProfile)EditorGUILayout.ObjectField("Profile",profile,typeof(ProceduralSkyProfile),false);
            if(profile==null && GUILayout.Button("Create default profile (Resources)"))
            {
                if(!AssetDatabase.IsValidFolder("Assets/Piaaria/Resources")) AssetDatabase.CreateFolder("Assets/Piaaria","Resources");
                profile=AssetDatabase.LoadAssetAtPath<ProceduralSkyProfile>(ProfilePath);
                if(profile==null) { profile=CreateInstance<ProceduralSkyProfile>(); AssetDatabase.CreateAsset(profile,ProfilePath); AssetDatabase.SaveAssets(); }
            }
            var director=TimeOfDayLightingDirector.Active;
            using(new EditorGUI.DisabledScope(!Application.isPlaying || director==null))
            {
                if(GUILayout.Button("Use selected profile in Play Mode") && profile!=null) director.proceduralSkyProfile=profile;
                if(director!=null)
                {
                    int n=EditorGUILayout.IntSlider("Night (-1 = live)",director.previewSkyNight,-1,3);
                    director.previewSkyNight=n;
                    bool locked=EditorGUILayout.Toggle("Freeze clock",director.lockTimeForTests);
                    director.lockTimeForTests=locked;
                    float h=EditorGUILayout.Slider("Hour",director.currentClockHours,0f,23.99f);
                    if(Mathf.Abs(h-director.currentClockHours)>0.001f) director.SetClockHours(h);
                    EditorGUILayout.BeginHorizontal();
                    foreach(float anchor in new[]{17f,19f,22f,2f})
                        if(GUILayout.Button(anchor+"h")) director.SetClockHours(anchor);
                    EditorGUILayout.EndHorizontal();
                    if(GUILayout.Button("Return to live night / default profile")) { director.previewSkyNight=-1; director.proceduralSkyProfile=null; director.lockTimeForTests=false; }
                }
            }
            if(Application.isPlaying && director==null) EditorGUILayout.HelpBox("No TimeOfDayLightingDirector in this scene.",MessageType.Warning);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(profile!=null)
            {
                UnityEditor.Editor.CreateCachedEditor(profile,null,ref inspector);
                inspector.OnInspectorGUI();
                if(GUILayout.Button("Save profile")) { EditorUtility.SetDirty(profile); AssetDatabase.SaveAssets(); }
            }
            EditorGUILayout.EndScrollView();
        }
        private void OnInspectorUpdate() { if(Application.isPlaying) Repaint(); }
    }
}
