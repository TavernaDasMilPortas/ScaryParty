using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using ScaryParty.Pizzeria.Presentation;
using ScaryParty.Player;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    public class AttachmentStudioWindow : OdinEditorWindow
    {
        private const string CharacterPath = "Assets/Piaaria/Prefabs/Characters/CharacterVisual.prefab";
        private enum Context { RemoteRight, RemoteLeft, FirstPersonRight, FirstPersonLeft, [LabelText("Costas / bandoleira / mochila")] Back }
        private enum Manipulator { None, Move, Rotate, Scale }

        [HorizontalGroup("Main", Width=330), VerticalGroup("Main/Controls"), Title("1. Conteúdo")]
        [ValueDropdown(nameof(Profiles)), OnValueChanged(nameof(LoadDraft)), Tooltip("Perfil de apresentação usado no gameplay.")]
        public ItemPresentationProfile Profile;
        [VerticalGroup("Main/Controls"), AssetsOnly, OnValueChanged(nameof(ChangeCharacter)), Tooltip("Prefab original não é alterado.")]
        public GameObject Character;
        [VerticalGroup("Main/Controls"), Button("Escopeta — encaixe nas costas")]
        private void EditSlungWeapon()=>OpenSlungWeapon();
        [VerticalGroup("Main/Controls"), Button("Mochila — encaixe nas costas")]
        private void EditBackpack()=>OpenBackpack();
        [VerticalGroup("Main/Controls"), OnValueChanged(nameof(LoadDraft)), SerializeField]
        private Context context;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(IsBackpack)), OnValueChanged(nameof(Rebuild)), SerializeField]
        [LabelText("Mochila de referência"), Tooltip("Arraste a mochila com DeliveryBagAuthoring da cena ou prefab. A prévia usa a mesma normalização da gameplay.")]
        private ScaryParty.Pizzeria.Authoring.DeliveryBagAuthoring backpackSource;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(IsBackpack)), Button("Atualizar referência da mochila")]
        private void RefreshBackpackReference()
        {
            if (backpackSource == null) backpackSource = BackAttachmentProfileEditor.FindSource();
            BackAttachmentProfileEditor.CaptureReference(Profile, backpackSource);
            Rebuild();
        }
        [VerticalGroup("Main/Controls"), ShowIf(nameof(IsBack)), InfoBox("Salvar ativa o encaixe nas costas na gameplay. Escopeta: guardar com G. Mochila: vestir com E. Poses das mãos ficam independentes. Outras armas só aparecem nas costas se a gameplay permitir guardá-las.")]
        [ShowInInspector, ReadOnly, DisplayAsString]
        private string BackContextLabel => IsBackpack ? "Mochila de entregas" : "Arma nas costas";
        [VerticalGroup("Main/Controls"), Title("2. Calibração do rig"), ValueDropdown(nameof(EndpointProfiles)), OnValueChanged(nameof(SelectCalibration))]
        [Tooltip("Perfil compartilhado por personagem. Crie uma vez e reutilize em todos os itens."), SerializeField]
        private BoneEndpointProfile endpointProfile;
        [VerticalGroup("Main/Controls"), ButtonGroup("Main/Controls/Bake"), Button("Gerar estimativas"), Tooltip("Usa a hierarquia. Não substitui Tails reais importados nem calibrações manuais.")]
        private void Bake()
        {
            endpointProfile=BoneEndpointBaker.GetOrCreate(Character);
            if(endpointProfile==null){EditorUtility.DisplayDialog("Rig","Selecione um prefab com CharacterVisualController.","OK");return;}
            BoneEndpointBaker.BakeEstimates(endpointProfile);SelectCalibration();
        }
        [ButtonGroup("Main/Controls/Bake"), Button("Importar JSON"), Tooltip("Selecione o relatório inspect do Animation Studio (headWorld/tailWorld).")]
        private void ImportEndpoints()
        {
            var file=EditorUtility.OpenFilePanel("Relatório inspect do Blender","","json");
            if(string.IsNullOrEmpty(file))return;
            endpointProfile=BoneEndpointBaker.GetOrCreate(Character);
            if(endpointProfile==null){EditorUtility.DisplayDialog("Rig","Selecione um prefab com CharacterVisualController.","OK");return;}
            BoneEndpointBaker.Import(endpointProfile,file,SelectCalibration);
        }
        [VerticalGroup("Main/Controls"), ShowInInspector, ReadOnly, DisplayAsString, ShowIf(nameof(HasCalibration))]
        private string Calibration => endpointProfile==null?"":endpointProfile.calibrationReport;
        [VerticalGroup("Main/Controls"), Title("3. Âncora"), ShowIf(nameof(IsRemote)), OnValueChanged(nameof(ToggleOverride)), SerializeField]
        [Tooltip("Substitui o bone de mão padrão somente neste perfil.")]
        private bool overrideBone;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowBones)), ValueDropdown(nameof(Bones)), OnValueChanged(nameof(ChangeBone)), SerializeField]
        private string bonePath;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowBones)), EnumToggleButtons, OnValueChanged(nameof(RefreshPose)), SerializeField]
        private AttachmentEndpoint endpoint;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowTail)), OnValueChanged(nameof(RefreshPose)), SerializeField]
        [Tooltip("Tail do perfil compartilhado. Desmarque para ajustar este item independentemente.")]
        private bool useSharedTail;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowManualTail)), OnValueChanged(nameof(RefreshPose)), SerializeField]
        [Tooltip("Vetor no espaço local do bone; não é uma posição global.")]
        private Vector3 tailLocal;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowCustom)), OnValueChanged(nameof(RefreshPose)), SerializeField]
        private Vector3 customLocal;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowSocket)), ValueDropdown(nameof(SocketNames)), OnValueChanged(nameof(RefreshPose)), SerializeField]
        private string socketName;
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowBones)), ShowInInspector, ReadOnly, DisplayAsString]
        private string TailStatus => useSharedTail && SharedEntry!=null && SharedEntry.source!=BoneEndpointSource.Unknown
            ? SharedEntry.source.ToString() : tailLocal.sqrMagnitude>1e-10f ? "Local (manual/estimativa)" : "Desconhecido — importe ou estime";
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowTail)), Button("Estimar Tail deste bone")]
        private void SuggestTail()
        {
            var e=EstimateFor(bonePath);
            if(e==null || e.source==BoneEndpointSource.Unknown){EditorUtility.DisplayDialog("Tail","Não foi possível estimar. Importe o Blender ou informe um vetor local.","OK");return;}
            useSharedTail=false;tailLocal=e.tailLocal;RefreshPose();
        }
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowManualTail)), Button("Compartilhar Tail manual"), Tooltip("Atualiza a calibração do bone para os outros itens que usam o perfil.")]
        private void ShareTail()
        {
            if(ResolveSelectedBone()==null || tailLocal.sqrMagnitude<1e-10f)return;
            if(!HasCalibration)endpointProfile=BoneEndpointBaker.GetOrCreate(Character);
            if(!HasCalibration)return;
            if(!EditorUtility.DisplayDialog("Calibração compartilhada","Substituir o Tail compartilhado deste bone? Itens ligados a ele serão atualizados.","Compartilhar","Cancelar"))return;
            Undo.RecordObject(endpointProfile,"Compartilhar Tail");
            var entry=endpointProfile.FindBone(bonePath);
            if(entry==null){entry=new BoneEndpointEntry{bonePath=bonePath};endpointProfile.bones.Add(entry);}
            entry.tailLocal=tailLocal;entry.source=BoneEndpointSource.Manual;
            EditorUtility.SetDirty(endpointProfile);AssetDatabase.SaveAssets();useSharedTail=true;RefreshPose();
        }
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowBones)), SerializeField, Tooltip("Nome de um ponto reutilizável no perfil do rig.")]
        private string newSocketName="RightHandGrip";
        [VerticalGroup("Main/Controls"), ShowIf(nameof(ShowBones)), Button("Salvar âncora como socket")]
        private void SaveSocket()
        {
            if(ResolveSelectedBone()==null || string.IsNullOrWhiteSpace(newSocketName) || (ShowTail && !HasTail))return;
            if(!HasCalibration)endpointProfile=BoneEndpointBaker.GetOrCreate(Character);
            if(!HasCalibration)return;
            var point=CurrentBinding.Point;
            var name=newSocketName.Trim();var existing=endpointProfile.FindSocket(name,bonePath);
            if(existing!=null && !EditorUtility.DisplayDialog("Socket existente","Atualizar ponto compartilhado?","Atualizar","Cancelar"))return;
            Undo.RecordObject(endpointProfile,"Salvar socket");
            if(existing==null){existing=new NamedBoneSocket{bonePath=bonePath,socketName=name};endpointProfile.sockets.Add(existing);}
            existing.localPosition=point;socketName=name;customLocal=point;endpoint=AttachmentEndpoint.Socket;
            EditorUtility.SetDirty(endpointProfile);AssetDatabase.SaveAssets();RefreshPose();
        }
        [VerticalGroup("Main/Controls"), Button("Salvar bone padrão global da mão"), ShowIf(nameof(ShowGlobalHandSave)), GUIColor(.8f,.92f,1f)]
        [Tooltip("Define o bone e endpoint atuais como padrão global para esta mão no perfil do rig.")]
        private void SaveGlobalHand()
        {
            if(!HasCalibration || ResolveSelectedBone()==null)return;
            Undo.RecordObject(endpointProfile,"Salvar bone padrão global da mão");
            var b=CurrentBinding;b.enabled=true;
            endpointProfile.SetDefaultHand(IsLeft?0:1,b);
            EditorUtility.SetDirty(endpointProfile);
            foreach(var p in StudioAssetPicker.Find(typeof(ItemPresentationProfile)).OfType<ItemPresentationProfile>())
            {
                if(p==null)continue;
                bool changed=false;
                if(p.remoteRightAttachment.endpointProfile==null){p.remoteRightAttachment.endpointProfile=endpointProfile;changed=true;}
                if(p.remoteLeftAttachment.endpointProfile==null){p.remoteLeftAttachment.endpointProfile=endpointProfile;changed=true;}
                if(changed)EditorUtility.SetDirty(p);
            }
            AssetDatabase.SaveAssets();
            RefreshPose();
        }
        [VerticalGroup("Main/Controls"), Title("4. Pose do objeto"), OnValueChanged(nameof(RefreshPose)), SerializeField]
        [Tooltip("Posição local, rotação Euler em graus e escala. Independente da âncora escolhida.")]
        private ItemPoseOffset pose=ItemPoseOffset.Identity;
        [VerticalGroup("Main/Controls"), Button("Resetar offsets"), GUIColor(.8f,.85f,1f)]
        private void ResetOffsets(){pose=ItemPoseOffset.Identity;RefreshPose();}
        [VerticalGroup("Main/Controls"), Button("Salvar perfil",ButtonSizes.Large), GUIColor(.35f,.85f,.5f), EnableIf(nameof(CanSave))]
        private void SaveProfile()
        {
            if(!CanSave)return;
            if(IsBackpack && backpackSource!=null)BackAttachmentProfileEditor.CaptureReference(Profile,backpackSource);
            var targets=string.IsNullOrEmpty(Profile.presentationKey)
                ? new[]{Profile}
                : StudioAssetPicker.Find(typeof(ItemPresentationProfile)).OfType<ItemPresentationProfile>()
                    .Where(a=>a!=null && a.presentationKey==Profile.presentationKey).ToArray();
            if(targets.Length==0)targets=new[]{Profile};
            Undo.RecordObjects(targets,"Salvar encaixe");
            foreach(var p in targets)
            {
                switch(context)
                {
                    case Context.RemoteRight: p.remoteRightHandPose=pose;p.remoteRightAttachment=CurrentBinding;break;
                    case Context.RemoteLeft: p.remoteLeftHandPose=pose;p.remoteLeftAttachment=CurrentBinding;break;
                    case Context.FirstPersonRight: p.fpRightHandPose=pose;break;
                    case Context.FirstPersonLeft: p.fpLeftHandPose=pose;break;
                    case Context.Back: p.backPose=pose;p.backAttachment=CurrentBinding;p.useBackPose=true;break;
                }
                EditorUtility.SetDirty(p);
            }
            AssetDatabase.SaveAssets();PizzeriaContentStudioSession.NotifySessionChanged();
        }
        [VerticalGroup("Main/Controls"), Button("Recarregar do asset"), Tooltip("Descarta alterações ainda não salvas no item.")]
        private void LoadDraft()
        {
            var b=Profile==null?default:IsBack?Profile.backAttachment:IsRemote?Profile.RemoteAttachment(IsLeft?0:1):default;
            overrideBone=b.enabled;
            endpointProfile=b.endpointProfile!=null && b.endpointProfile.characterPrefab==Character?b.endpointProfile:BoneEndpointBaker.FindProfile(Character);
            var active=!overrideBone && IsRemote && HasCalibration?endpointProfile.DefaultHand(IsLeft?0:1):b;
            bonePath=active.bonePath;endpoint=active.endpoint;tailLocal=active.tailLocal;customLocal=active.customLocal;
            useSharedTail=active.useSharedTail && HasCalibration;socketName=active.socketName;
            pose=IsBack ? (Profile!=null && Profile.useBackPose ? Profile.backPose :
                IsBackpack ? BackAttachmentUtility.DefaultBackpackPose : BackAttachmentUtility.DefaultWeaponPose) :
                Profile==null?ItemPoseOffset.Identity:IsRemote?(IsLeft?Profile.remoteLeftHandPose:Profile.remoteRightHandPose):
                (IsLeft?Profile.fpLeftHandPose:Profile.fpRightHandPose);
            Rebuild();
            if(IsCharacter && (IsBack || overrideBone || HasCalibration) && ResolveSelectedBone()!=null && tailLocal.sqrMagnitude<1e-10f && !useSharedTail)
            {
                var estimate=EstimateFor(bonePath);if(estimate!=null)tailLocal=estimate.tailLocal;
                useSharedTail=SharedEntry!=null && SharedEntry.source!=BoneEndpointSource.Unknown;
                RefreshPose();
            }
        }

        [VerticalGroup("Main/Preview"), Title("Viewport • rig e encaixe"), OnValueChanged(nameof(RefreshPose))]
        public AnimationClip Clip;
        [VerticalGroup("Main/Preview"), PropertyRange(0,1), OnValueChanged(nameof(RefreshPose)), SerializeField]
        private float normalizedTime;
        [VerticalGroup("Main/Preview"), ToggleLeft, Tooltip("Head azul, Tail real verde, Tail estimado laranja. Clique num ponto ou segmento.")]
        public bool ShowSkeleton=true;
        [VerticalGroup("Main/Preview"), ToggleLeft, Tooltip("Mostra rótulos da âncora selecionada e do grip.")]
        public bool ShowMarkers=true;
        [VerticalGroup("Main/Preview"), EnumToggleButtons, SerializeField, Tooltip("Arraste as alças do objeto para mover, rotacionar ou escalar.")]
        private Manipulator gizmo=Manipulator.Move;
        [VerticalGroup("Main/Preview"), ButtonGroup("Main/Preview/Views"), Button("Enquadrar")]
        private void Frame(){FrameBounds();Repaint();}
        [ButtonGroup("Main/Preview/Views"), Button("Frente")]
        private void Front(){yaw=180;pitch=0;Repaint();}
        [ButtonGroup("Main/Preview/Views"), Button("Costas")]
        private void BackView(){yaw=0;pitch=10;Repaint();}
        [ButtonGroup("Main/Preview/Views"), Button("Lado")]
        private void Side(){yaw=90;pitch=0;Repaint();}
        [ButtonGroup("Main/Preview/Views"), Button("Bone")]
        private void FocusBone()
        {
            var bone=ResolveSelectedBone();if(bone==null)return;
            target=bone.TransformPoint(CurrentBinding.ResolvedTail*.5f);
            distance=Mathf.Clamp(bone.TransformVector(CurrentBinding.ResolvedTail).magnitude*3f,.18f,2f);Repaint();
        }

        private PreviewRenderUtility preview;
        private GameObject characterInstance;
        private ItemVisualWrapper wrapper;
        private Transform rigRoot,fpRoot,fpHand;
        private Transform[] rigBones=Array.Empty<Transform>();
        private Dictionary<string,BoneEndpointEntry> estimates=new Dictionary<string,BoneEndpointEntry>();
        private readonly Dictionary<Transform,Vector3> restPositions=new Dictionary<Transform,Vector3>();
        private readonly Dictionary<Transform,Quaternion> restRotations=new Dictionary<Transform,Quaternion>();
        private readonly Dictionary<Transform,Vector3> restScales=new Dictionary<Transform,Vector3>();
        private Vector3 target;
        private float yaw=180,pitch=10,distance=2;
        private int activeAxis=-1;
        private Vector2 dragDirection;
        private float dragWorldPerPixel;
        private bool IsBack=>context==Context.Back;
        private bool IsBackpack=>Profile!=null && Profile.presentationKey==BackAttachmentUtility.BackpackKey;
        private bool IsCharacter=>IsRemote || IsBack;
        private bool IsRemote=>context==Context.RemoteLeft || context==Context.RemoteRight;
        private bool IsLeft=>context==Context.RemoteLeft || context==Context.FirstPersonLeft;
        private bool ShowBones=>IsBack || (IsRemote && (overrideBone || HasCalibration));
        private bool ShowGlobalHandSave=>IsRemote && !overrideBone && HasCalibration;
        private bool ShowTail=>ShowBones && (endpoint==AttachmentEndpoint.Tail || endpoint==AttachmentEndpoint.Center);
        private bool ShowManualTail=>ShowTail && (!useSharedTail || SharedEntry==null || SharedEntry.source==BoneEndpointSource.Unknown);
        private bool ShowCustom=>ShowBones && endpoint==AttachmentEndpoint.Custom;
        private bool ShowSocket=>ShowBones && endpoint==AttachmentEndpoint.Socket;
        private bool HasCalibration=>endpointProfile!=null && endpointProfile.characterPrefab==Character;
        private BoneEndpointEntry SharedEntry=>HasCalibration?endpointProfile.FindBone(bonePath):null;
        private bool HasTail=>CurrentBinding.ResolvedTail.sqrMagnitude>1e-10f;
        private bool CanSave=>Profile!=null && (!IsBack || wrapper!=null) && (!ShowBones || (ResolveSelectedBone()!=null && rigRoot.GetComponent<CharacterVisualController>()!=null &&
            (!ShowTail || HasTail) && (!ShowSocket || (HasCalibration && endpointProfile.FindSocket(socketName,bonePath)!=null)))) &&
            pose.scale.x>0 && pose.scale.y>0 && pose.scale.z>0;
        private BoneAttachmentBinding CurrentBinding=>new BoneAttachmentBinding{enabled=IsBack || overrideBone,bonePath=bonePath,endpoint=endpoint,
            tailLocal=tailLocal,customLocal=customLocal,endpointProfile=HasCalibration?endpointProfile:null,useSharedTail=useSharedTail,socketName=socketName};

        [MenuItem("Tools/Scary Party/Wizards/Personagem & Interação/Attachment Studio",false,71)]
        public static void Open()=>OpenFor(null);
        [MenuItem("Tools/Scary Party/Wizards/Personagem & Interação/Armas e Pizza",false,72)]
        public static void OpenCombatAndPizza()
        {
            var profile = Resources.Load<ItemPresentationProfile>("CombatAssets/Profile_Pistol");
            if (profile == null) profile = AssetDatabase.LoadAssetAtPath<ItemPresentationProfile>("Assets/Piaaria/ScriptableObjects/Pizzeria/Profiles/Profile_Pizza.asset");
            OpenFor(profile);
        }
        [MenuItem("Tools/Scary Party/Armas/Ajustar pizza (duas mãos)",false,103)]
        public static void OpenPizza() => OpenFor(AssetDatabase.LoadAssetAtPath<ItemPresentationProfile>("Assets/Piaaria/ScriptableObjects/Pizzeria/Profiles/Profile_Pizza.asset"));
        public static void OpenFor(ItemPresentationProfile profile)
        {
            var w=GetWindow<AttachmentStudioWindow>("Attachment Studio");
            w.minSize=new Vector2(850,580);
            if(profile!=null)w.Profile=profile;
            if(w.Character==null)w.Character=AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);
            w.context=Context.RemoteRight;
            w.LoadDraft();w.Show();
        }
        public static void OpenBack(ItemPresentationProfile profile)
        {
            if(profile==null){Debug.LogWarning("Instale o perfil da arma no Armory Studio primeiro.");return;}
            OpenFor(profile);
            var w=GetWindow<AttachmentStudioWindow>();
            w.context=Context.Back;
            if(w.IsBackpack)w.backpackSource=BackAttachmentProfileEditor.FindSource();
            w.LoadDraft();w.BackView();
        }
        [MenuItem("Tools/Scary Party/Armas/Ajustar mochila nas costas",false,104)]
        public static void OpenBackpack()
        {
            OpenBack(BackAttachmentProfileEditor.GetBackpackProfile());
        }
        [MenuItem("Tools/Scary Party/Armas/Ajustar escopeta nas costas",false,105)]
        public static void OpenSlungWeapon()
        {
            OpenBack(Resources.Load<ItemPresentationProfile>("CombatAssets/Profile_Shotgun"));
        }
        protected override void OnEnable()
        {
            base.OnEnable();
            if(Character==null)Character=AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);
            Undo.undoRedoPerformed+=OnUndo;EditorApplication.delayCall+=InitialBuild;
        }
        private void InitialBuild(){if(this!=null && preview==null)LoadDraft();}
        private void OnUndo(){LoadDraft();}
        protected override void OnDestroy()
        {
            Undo.undoRedoPerformed-=OnUndo;EditorApplication.delayCall-=InitialBuild;
            DisposePreview();base.OnDestroy();
        }
        private void DisposePreview()
        {
            if(preview!=null){preview.Cleanup();preview=null;}
            characterInstance=null;wrapper=null;rigRoot=null;fpRoot=null;fpHand=null;
            rigBones=Array.Empty<Transform>();estimates.Clear();restPositions.Clear();restRotations.Clear();restScales.Clear();activeAxis=-1;
        }
        private ValueDropdownList<ItemPresentationProfile> Profiles()
        {
            var list=new ValueDropdownList<ItemPresentationProfile>();
            var all=StudioAssetPicker.Find(typeof(ItemPresentationProfile)).OfType<ItemPresentationProfile>().Where(a=>a!=null);
            foreach(var g in all.GroupBy(a=>string.IsNullOrEmpty(a.presentationKey)?a.name:a.presentationKey).OrderBy(g=>g.Key))
            {
                var rep=g.FirstOrDefault(a=>a.name=="Profile_"+a.presentationKey) ?? g.First();
                var count=g.Count();
                list.Add(count>1?$"{g.Key} ({count} perfis)":g.Key,rep);
            }
            return list;
        }
        private ValueDropdownList<BoneEndpointProfile> EndpointProfiles()
        {
            var list=new ValueDropdownList<BoneEndpointProfile>();list.Add("Nenhum (local)",null);
            foreach(var a in StudioAssetPicker.Find(typeof(BoneEndpointProfile)).OfType<BoneEndpointProfile>())
                if(a.characterPrefab==Character)list.Add(a.name,a);
            return list;
        }
        private ValueDropdownList<string> Bones()
        {
            var list=new ValueDropdownList<string>();
            foreach(var t in rigBones)
            {
                var path=BoneEndpointBaker.PathOf(t,rigRoot);list.Add(path,path);
            }
            if(ResolveSelectedBone()!=null && !rigBones.Contains(ResolveSelectedBone()))list.Add(bonePath,bonePath);
            return list;
        }
        private ValueDropdownList<string> SocketNames()
        {
            var list=new ValueDropdownList<string>();
            if(HasCalibration)foreach(var socket in endpointProfile.sockets)
                if(socket!=null && socket.bonePath==bonePath)list.Add(socket.socketName,socket.socketName);
            return list;
        }
        private Transform ResolveSelectedBone()=>rigRoot==null || string.IsNullOrEmpty(bonePath)?null:rigRoot.Find(bonePath);
        private BoneEndpointEntry EstimateFor(string path)=>path!=null && estimates.TryGetValue(path,out var e)?e:null;
        private void SelectCalibration()
        {
            StudioAssetPicker.Clear();
            useSharedTail=SharedEntry!=null && SharedEntry.source!=BoneEndpointSource.Unknown;
            RefreshPose();
        }
        private void ChangeCharacter()
        {
            endpointProfile=BoneEndpointBaker.FindProfile(Character);bonePath=null;useSharedTail=false;tailLocal=Vector3.zero;socketName=null;Rebuild();
        }
        private void ToggleOverride()
        {
            if(overrideBone && ResolveSelectedBone()==null && rigRoot!=null)
            {
                var ctrl=rigRoot.GetComponent<CharacterVisualController>();
                var hand=ctrl!=null?(IsLeft?ctrl.LeftHandBone:ctrl.RightHandBone):null;
                if(hand!=null && hand!=rigRoot && hand.IsChildOf(rigRoot)){bonePath=BoneEndpointBaker.PathOf(hand,rigRoot);ChangeBone();return;}
            }
            RefreshPose();
        }
        private void ChangeBone()
        {
            var e=EstimateFor(bonePath);
            tailLocal=e!=null?e.tailLocal:Vector3.zero;customLocal=Vector3.zero;socketName=null;
            useSharedTail=SharedEntry!=null && SharedEntry.source!=BoneEndpointSource.Unknown;
            if(endpoint==AttachmentEndpoint.Socket)endpoint=AttachmentEndpoint.Head;
            RefreshPose();
        }
        private static void DisableScripts(GameObject go)
        {
            foreach(var b in go.GetComponentsInChildren<MonoBehaviour>(true))if(b!=null)b.enabled=false;
            foreach(var c in go.GetComponentsInChildren<Collider>(true))c.enabled=false;
        }
        private void Rebuild()
        {
            DisposePreview();if(Character==null)return;
            preview=new PreviewRenderUtility();
            preview.cameraFieldOfView=60;preview.camera.nearClipPlane=.01f;preview.camera.farClipPlane=100;
            preview.camera.clearFlags=CameraClearFlags.Color;preview.camera.backgroundColor=new Color(.12f,.14f,.17f);
            preview.lights[0].intensity=1.4f;preview.lights[0].transform.rotation=Quaternion.Euler(45,35,0);
            preview.lights[1].intensity=.8f;preview.lights[1].transform.rotation=Quaternion.Euler(30,220,0);
            characterInstance=UnityEngine.Object.Instantiate(Character);characterInstance.hideFlags=HideFlags.HideAndDontSave;
            DisableScripts(characterInstance);preview.AddSingleGO(characterInstance);
            var ctrl=characterInstance.GetComponentInChildren<CharacterVisualController>(true);
            rigRoot=ctrl!=null?ctrl.transform:characterInstance.transform;
            rigBones=BoneEndpointBaker.Bones(rigRoot);
            if(IsBack && string.IsNullOrEmpty(bonePath))
            {
                var mount=BackAttachmentUtility.DefaultMount(rigRoot);
                if(mount!=null && mount!=rigRoot)bonePath=BoneEndpointBaker.PathOf(mount,rigRoot);
            }
            estimates=BoneEndpointBaker.Estimate(rigRoot).ToDictionary(e=>e.bonePath);
            foreach(var t in characterInstance.GetComponentsInChildren<Transform>(true))
            {restPositions[t]=t.localPosition;restRotations[t]=t.localRotation;restScales[t]=t.localScale;}
            var fp=new GameObject("Preview camera socket");fp.hideFlags=HideFlags.HideAndDontSave;preview.AddSingleGO(fp);fpRoot=fp.transform;
            fpHand=new GameObject("Hand").transform;fpHand.SetParent(fpRoot,false);fpHand.localPosition=new Vector3(IsLeft?-.32f:.32f,-.25f,.45f);
            var previewModel = IsBackpack && backpackSource!=null ? BackAttachmentUtility.CreateBackpackModel(backpackSource) :
                Profile!=null && Profile.visualPrefab!=null ? UnityEngine.Object.Instantiate(Profile.visualPrefab) : null;
            if(previewModel!=null)
            {
                var go=new GameObject("Attachment preview");go.hideFlags=HideFlags.HideAndDontSave;preview.AddSingleGO(go);
                wrapper=go.AddComponent<ItemVisualWrapper>();
                DisableScripts(previewModel);wrapper.BindVisual(Profile,previewModel);
            }
            RefreshPose();FrameBounds();
        }
        private void FrameBounds()
        {
            if(characterInstance==null)return;
            var renderers=characterInstance.GetComponentsInChildren<Renderer>(true).Where(r=>wrapper==null || !r.transform.IsChildOf(wrapper.transform)).ToArray();
            if(renderers.Length==0){target=Vector3.up*.5f;distance=2;return;}
            var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            target=bounds.center;distance=Mathf.Max(.2f,bounds.extents.magnitude*2.8f);
        }
        private Transform ResolveSocket()
        {
            if(!IsCharacter)return fpHand;
            var selected=CurrentBinding.Resolve(rigRoot);if(selected!=null)return selected;
            if(IsBack)return BackAttachmentUtility.DefaultMount(rigRoot);
            var ctrl=rigRoot.GetComponent<CharacterVisualController>();
            var hand=ctrl!=null?(IsLeft?ctrl.LeftHandBone:ctrl.RightHandBone):null;
            return hand!=null?hand:rigRoot;
        }
        private void RefreshPose()
        {
            if(characterInstance==null)return;
            foreach(var kv in restPositions)if(kv.Key!=null)
            {kv.Key.localPosition=kv.Value;kv.Key.localRotation=restRotations[kv.Key];kv.Key.localScale=restScales[kv.Key];}
            if(Clip!=null)Clip.SampleAnimation(characterInstance,normalizedTime*Clip.length);
            foreach(var r in characterInstance.GetComponentsInChildren<Renderer>(true))
                if(wrapper==null || !r.transform.IsChildOf(wrapper.transform))r.enabled=IsCharacter;
            if(wrapper!=null)
            {
                var p=pose;var socket=ResolveSocket();
                if(IsCharacter && CurrentBinding.Resolve(rigRoot)!=null)p.position+=CurrentBinding.Point;
                wrapper.AttachTo(socket,p,0);
            }
            Repaint();
        }

        [VerticalGroup("Main/Preview"), OnInspectorGUI]
        private void DrawViewport()
        {
            var rect=GUILayoutUtility.GetRect(180,10000,380,10000,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            if(preview==null || characterInstance==null){EditorGUI.HelpBox(rect,"Selecione um personagem.",MessageType.Info);return;}
            if(IsBackpack && wrapper==null)
            {
                EditorGUI.HelpBox(rect,"Arraste uma mochila com DeliveryBagAuthoring para Mochila de referência e clique em Atualizar referência da mochila. Abra a cena da pizzaria ou seu prefab para selecionar a mochila.",MessageType.Info);
                return;
            }
            var e=Event.current;int id=GUIUtility.GetControlID(FocusType.Passive);
            if(e.type==EventType.MouseDown && rect.Contains(e.mousePosition) && e.button<=2)
            {
                if(e.button==0 && !e.alt && !e.shift)
                {
                    if(TryGizmo(rect,e.mousePosition)){GUIUtility.hotControl=id;e.Use();return;}
                    if(IsCharacter && ShowSkeleton && PickBone(rect,e.mousePosition)){e.Use();return;}
                }
                GUIUtility.hotControl=id;e.Use();
            }
            else if(e.type==EventType.MouseDrag && GUIUtility.hotControl==id)
            {
                if(activeAxis>=0)DragGizmo(e.delta);
                else if(e.button==2 || e.shift){var q=Quaternion.Euler(pitch,yaw,0);target-=(q*Vector3.right*e.delta.x-q*Vector3.up*e.delta.y)*distance*.002f;}
                else{yaw+=e.delta.x*.6f;pitch=Mathf.Clamp(pitch+e.delta.y*.6f,-85,85);}
                e.Use();Repaint();
            }
            else if(e.type==EventType.MouseUp && GUIUtility.hotControl==id){GUIUtility.hotControl=0;activeAxis=-1;e.Use();}
            else if(e.type==EventType.ScrollWheel && rect.Contains(e.mousePosition)){distance=Mathf.Clamp(distance*Mathf.Exp(e.delta.y*.07f),.05f,50f);e.Use();Repaint();}
            if(e.type!=EventType.Repaint)return;
            preview.BeginPreview(rect,GUIStyle.none);
            var camera=preview.camera;camera.aspect=rect.width/Mathf.Max(1,rect.height);
            if(IsCharacter){var q=Quaternion.Euler(pitch,yaw,0);camera.transform.SetPositionAndRotation(target-q*Vector3.forward*distance,q);}
            else camera.transform.SetPositionAndRotation(fpRoot.position,fpRoot.rotation);
            preview.Render(true);GUI.DrawTexture(rect,preview.EndPreview(),ScaleMode.StretchToFill,false);
            GUI.BeginClip(rect);
            var local=new Rect(0,0,rect.width,rect.height);
            if(IsCharacter && ShowSkeleton)DrawSkeleton(local);
            if(IsCharacter && ShowMarkers)DrawMarkers(local);
            DrawGizmo(local);
            GUI.Label(new Rect(8,8,local.width-16,22),IsCharacter?"Clique: bone • Ctrl+clique: Tail • Alt+arrastar: orbitar • Scroll: zoom":"FP: câmera fixa (aproximação)",EditorStyles.whiteMiniLabel);
            if(IsCharacter && ShowSkeleton)GUI.Label(new Rect(8,local.height-24,local.width-16,20),"Head azul | Blender verde | estimado laranja | manual lilás",EditorStyles.whiteMiniLabel);
            GUI.EndClip();
        }
        private bool Project(Rect r,Vector3 world,out Vector2 point)
        {
            var v=preview.camera.WorldToViewportPoint(world);point=new Vector2(r.x+v.x*r.width,r.y+(1-v.y)*r.height);return v.z>0;
        }
        private bool GetTail(Transform bone,out Vector3 tail,out BoneEndpointSource source)
        {
            string path=BoneEndpointBaker.PathOf(bone,rigRoot);
            var entry=HasCalibration?endpointProfile.FindBone(path):null;
            if(path==bonePath && !useSharedTail && tailLocal.sqrMagnitude>1e-10f)
            {
                tail=bone.TransformPoint(tailLocal);var estimated=EstimateFor(path);
                source=estimated!=null && (estimated.tailLocal-tailLocal).sqrMagnitude<1e-10f?estimated.source:BoneEndpointSource.Manual;
                return true;
            }
            if(entry==null || entry.source==BoneEndpointSource.Unknown)entry=EstimateFor(path);
            if(entry==null || entry.source==BoneEndpointSource.Unknown)
            {tail=bone.position;source=BoneEndpointSource.Unknown;return false;}
            tail=bone.TransformPoint(entry.tailLocal);source=entry.source;return true;
        }
        private static readonly Color HeadColor=new Color(.2f,.85f,1);
        private static Color TailColor(BoneEndpointSource source)=>source==BoneEndpointSource.BlenderRest?new Color(.25f,.95f,.4f):
            source==BoneEndpointSource.Manual?new Color(.75f,.6f,1):new Color(1,.65f,.2f);
        private static void Line(Vector2 a,Vector2 b,Color color,float width)
        {
            var old=Handles.color;Handles.color=color;Handles.DrawAAPolyLine(width,new Vector3(a.x,a.y),new Vector3(b.x,b.y));Handles.color=old;
        }
        private static void Dot(Vector2 p,Color color,float size)=>EditorGUI.DrawRect(new Rect(p.x-size*.5f,p.y-size*.5f,size,size),color);
        private void DrawSkeleton(Rect r)
        {
            Handles.BeginGUI();
            foreach(var b in rigBones)
            {
                if(b==null || !Project(r,b.position,out var h))continue;
                bool selected=b==ResolveSelectedBone();
                if(GetTail(b,out var tail,out var source) && Project(r,tail,out var t))
                {Line(h,t,selected?Color.yellow:new Color(.55f,.72f,.85f,.8f),selected?4:2);Dot(t,TailColor(source),selected?8:5);}
                Dot(h,HeadColor,selected?8:5);
            }
            Handles.EndGUI();
        }
        private void DrawMarkers(Rect r)
        {
            var bone=ResolveSelectedBone();if(bone==null)return;
            Mark(r,bone.position,HeadColor,"Head");
            if(GetTail(bone,out var tail,out var source))
            {
                Mark(r,tail,TailColor(source),"Tail");
                Mark(r,(bone.position+tail)*.5f,Color.white,"Center");
            }
            if(wrapper!=null)Mark(r,wrapper.GripPoint!=null?wrapper.GripPoint.position:wrapper.transform.position,Color.yellow,"Grip");
        }
        private void Mark(Rect r,Vector3 world,Color color,string label)
        {
            if(!Project(r,world,out var p) || !r.Contains(p))return;
            Dot(p,color,8);GUI.Label(new Rect(p.x+7,p.y-10,75,20),label,EditorStyles.whiteMiniLabel);
        }
        private bool PickBone(Rect r,Vector2 mouse)
        {
            float best=11;Transform picked=null;AttachmentEndpoint point=AttachmentEndpoint.Head;
            bool preferTail=Event.current.control || Event.current.command;
            foreach(var b in rigBones)
            {
                if(!Project(r,b.position,out var h))continue;
                float d=Vector2.Distance(h,mouse)+(preferTail?2f:0f)+(b==ResolveSelectedBone()?0f:.3f);
                if(d<best){best=d;picked=b;point=AttachmentEndpoint.Head;}
                if(GetTail(b,out var tail,out _) && Project(r,tail,out var t))
                {
                    d=Vector2.Distance(t,mouse)+(preferTail?0f:1f)+(b==ResolveSelectedBone()?0f:.3f);
                    if(d<best){best=d;picked=b;point=AttachmentEndpoint.Tail;}
                    var segment=t-h;float fraction=segment.sqrMagnitude>1e-6f?Mathf.Clamp01(Vector2.Dot(mouse-h,segment)/segment.sqrMagnitude):0;
                    d=Vector2.Distance(mouse,h+segment*fraction)+3f;
                    if(d<best){best=d;picked=b;point=AttachmentEndpoint.Center;}
                }
            }
            if(picked==null)return false;
            var path=BoneEndpointBaker.PathOf(picked,rigRoot);
            if(path!=bonePath){bonePath=path;ChangeBone();}
            overrideBone=true;endpoint=point;
            if(point!=AttachmentEndpoint.Head && !HasTail)
            {
                var entry=EstimateFor(path);
                if(entry!=null)tailLocal=entry.tailLocal;
                useSharedTail=SharedEntry!=null && SharedEntry.source!=BoneEndpointSource.Unknown;
            }
            RefreshPose();return true;
        }
        private static readonly Color[] AxisColors={new Color(1,.3f,.3f),new Color(.35f,1,.4f),new Color(.3f,.55f,1)};
        private static readonly Vector3[] Axes={Vector3.right,Vector3.up,Vector3.forward};
        private bool GizmoAxis(Rect rect,int axis,out Vector2 origin,out Vector2 end,out float localLength)
        {
            origin=end=Vector2.zero;localLength=0;
            if(wrapper==null || gizmo==Manipulator.None)return false;
            var socket=ResolveSocket();if(socket==null)return false;
            Vector3 pos=wrapper.transform.position;
            Vector3 localAxis=gizmo==Manipulator.Scale?Quaternion.Euler(pose.rotationEuler)*Axes[axis]:Axes[axis];
            Vector3 worldAxis=socket.TransformVector(localAxis);
            float worldLength=Mathf.Max(.035f,Vector3.Distance(preview.camera.transform.position,pos)*.14f);
            if(worldAxis.sqrMagnitude<1e-10f)return false;
            localLength=worldLength/worldAxis.magnitude;
            return Project(rect,pos,out origin) && Project(rect,pos+worldAxis*localLength,out end);
        }
        private void DrawGizmo(Rect r)
        {
            if(wrapper==null || gizmo==Manipulator.None)return;
            Handles.BeginGUI();
            for(int i=0;i<3;i++)if(GizmoAxis(r,i,out var a,out var b,out _))
            {
                Line(a,b,AxisColors[i],activeAxis==i?5:3);Dot(b,AxisColors[i],9);
                GUI.Label(new Rect(b.x+5,b.y-10,20,20),"XYZ"[i].ToString(),EditorStyles.whiteMiniLabel);
            }
            Handles.EndGUI();
        }
        private bool TryGizmo(Rect r,Vector2 mouse)
        {
            activeAxis=-1;float best=9;
            for(int i=0;i<3;i++)if(GizmoAxis(r,i,out var a,out var b,out var localLength))
            {
                var delta=b-a;if(delta.magnitude<12)continue;
                var d=Vector2.Distance(mouse,b);if(d>=best)continue;
                best=d;activeAxis=i;dragDirection=delta.normalized;dragWorldPerPixel=localLength/delta.magnitude;
            }
            return activeAxis>=0;
        }
        private void DragGizmo(Vector2 delta)
        {
            if(activeAxis<0)return;
            float amount=Vector2.Dot(delta,dragDirection);
            switch(gizmo)
            {
                case Manipulator.Move: pose.position+=Axes[activeAxis]*(amount*dragWorldPerPixel);break;
                case Manipulator.Rotate: pose.rotationEuler+=Axes[activeAxis]*(amount*1.2f);break;
                case Manipulator.Scale:
                    var scale=pose.scale;scale[activeAxis]=Mathf.Clamp(scale[activeAxis]*Mathf.Exp(amount*.015f),.001f,100f);pose.scale=scale;break;
            }
            RefreshPose();
        }
    }
}
