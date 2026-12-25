using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace LightlessKiss {
public sealed class Setup : EditorWindow {
    public const string Version="0.1.18";
    const string PrefabFolder="Assets/LightlessKiss/Prefabs";
    const string Folder=PrefabFolder+"/Generated";
    const string SharedFolder=Folder+"/Shared";
    // The mouth prefab path carries the version so a new release always generates a fresh
    // prefab with the new defaults instead of finding (and keeping) an older one.
    const string MouthPath=PrefabFolder+"/Lightless Kiss Mouth v"+Version+".prefab";
    const string FingerPath=PrefabFolder+"/Lightless Kiss Activator.prefab";
    const string BreathMaterialPath=SharedFolder+"/Breath Material.mat";
    const string BreathTexturePath=SharedFolder+"/Breath Puffs.asset";
    const string StrandShader="LightlessKiss/Contact Strand", BreathShader="LightlessKiss/Breath";
    const string MouthTag="LightlessKiss/Mouth/v1", FingerTag="LightlessKiss/Activator/v1";
    // Mouth-to-mouth leader election (only one of two Lightless Kiss mouths draws the strand).
    const string LeaderTag="LightlessKiss/Leader/v1";
    // Original RKS senders are 3 cm spheres; ours are 2 mm. Legacy touch receivers are shrunk
    // by the difference so RKS users must come as close as Lightless Kiss users.
    const float LegacySenderExtra=.028f;
    // SPS plug envelope: a capsule along the whole (undeformed) shaft, radius = plug radius.
    const string PlugCloseTag="TPS_Pen_Close";
    // Plugs have no usable distance value (their channel sender is a sphere the size of the
    // plug), so the release band is a second, larger close-touch receiver.
    const float PlugReleaseFactor=1.4f;
    // Parameter IDs. New installations use this fixed prefix so saved menu choices survive
    // future prefab updates. Applying settings to an existing installation keeps its prefix.
    const string StablePrefix="LK_00000000a1";
    static readonly string[] AllNames={"Mouth","Finger","Sps","Plug"};

    // ------------------------------------------------------------------ settings model
    sealed class Values {
        public float reach=.45f;
        // Activation zones (touch receiver radius; our senders add 2 mm). Baseline = the original:
        // its mouth sender, activator sender and receivers are all 3 cm spheres, so mouth-to-mouth
        // and finger-to-lips arm at a ~6 cm centre distance. 0.058 + 0.002 reproduces that.
        // SPS: the original's DPS contacts are also 3 cm + 3 cm. SPS senders differ (the plug's
        // close capsule already spans the shaft), so 4 cm is roomy without triggering from afar.
        public float mouthNear=.058f, fingerNear=.058f, spsNear=.04f;
        // Visual preset measured from the reference: ~0.12 mm thread, ~0.65 mm end droplets,
        // small sparkles, ~3 cm final droop. Tuned after in-game feedback: 34.5% base opacity
        // (reference 30%) and a 6 s ease-in fade (reference 5 s).
        public float thread=.00012f, bead=.00065f, droop=.032f, highlight=5f, variation=.18f;
        public Color tint=new Color(1,1,1,.345f);
        public float armDelay=1f, duration=6f, cooldown=1f, breathDelay=1f;
        public bool breakEnd=true, breath=true, breathFirstPerson=false, strandFirstPerson=true;
        public bool sps=true, ownSps=false, plugs=true, ownPlugs=false, legacyTags=true;
        public string channels="head", plugChannels="_public";
        public void ResetLookAndTiming(){
            var d=new Values();
            mouthNear=d.mouthNear;fingerNear=d.fingerNear;spsNear=d.spsNear;legacyTags=d.legacyTags;
            thread=d.thread;bead=d.bead;droop=d.droop;highlight=d.highlight;variation=d.variation;tint=d.tint;
            armDelay=d.armDelay;duration=d.duration;cooldown=d.cooldown;breathDelay=d.breathDelay;breakEnd=d.breakEnd;
            breath=d.breath;breathFirstPerson=d.breathFirstPerson;strandFirstPerson=d.strandFirstPerson;
        }
    }

    Transform selected;
    Installation installed;
    Values v=new Values();
    string status="", warning="";
    bool pending;
    Vector2 scroll;

    // ------------------------------------------------------------------ menu entries
    [InitializeOnLoadMethod]
    static void OnLoad(){EditorApplication.delayCall+=AutoCreate;}
    static void AutoCreate(){
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        if(!SdkSupported()){ReportOldSdk(true);return;}
        if(EditorApplication.isCompiling || EditorApplication.isUpdating){EditorApplication.delayCall+=AutoCreate;return;}
        if(AssetDatabase.LoadAssetAtPath<GameObject>(MouthPath) && AssetDatabase.LoadAssetAtPath<GameObject>(FingerPath))return;
        try{GenerateMissing();}catch(Exception e){Debug.LogWarning("Lightless Kiss could not generate its prefabs: "+e.Message+". Use Tools > Lightless Kiss > Generate or locate prefabs after the SDK and VRCFury are ready.");}
    }
    [MenuItem("Tools/Lightless Kiss/Generate or locate prefabs")]
    static void Locate(){if(!SdkSupported()){ReportOldSdk(false);return;}try{GenerateMissing();var obj=AssetDatabase.LoadAssetAtPath<GameObject>(MouthPath);Selection.activeObject=obj;EditorGUIUtility.PingObject(obj);}catch(Exception e){Debug.LogException(e);}}
    [MenuItem("Tools/Lightless Kiss/Settings")]
    [MenuItem("Tools/Lightless Kiss/Setup")]
    static void Open(){var w=GetWindow<Setup>("Lightless Kiss Settings");w.Load(Selection.activeTransform);}
    [MenuItem("GameObject/Lightless Kiss/Snap selected prop to default bone",false,30)]
    static void Snap(){
        var t=Selection.activeTransform;var i=Find(t);bool finger=i==null;var f=FindActivator(t);var root=i!=null?i.root:f;
        if(!root){Debug.LogWarning("Select a Lightless Kiss mouth or activator.");return;}
        var avatar=root.GetComponentInParent<VRCAvatarDescriptor>();var anim=avatar?avatar.GetComponent<Animator>():null;
        if(!anim || !anim.isHuman){Debug.LogWarning("Humanoid avatar not found. Position manually and set Armature Link's target in its inspector.");return;}
        var bone=anim.GetBoneTransform(finger?HumanBodyBones.RightIndexDistal:HumanBodyBones.Head);
        if(!bone){Debug.LogWarning("Default bone not found. Position manually and set Armature Link's target in its inspector.");return;}
        Undo.RecordObject(root,"Snap Lightless Kiss to bone");root.position=bone.position;Dirty(root);Selection.activeGameObject=root.gameObject;
        Debug.Log("Lightless Kiss snapped to default bone. Move the marker to the actual lip or fingertip. This does not change the Armature Link target.",root);
    }
    static Transform FindActivator(Transform t){for(;t;t=t.parent){if(HasTag(t.GetComponent<VRCContactSender>(),FingerTag))return t;if(t.GetComponent<VRCAvatarDescriptor>())break;}return null;}
    static Installation Find(Transform t){for(;t;t=t.parent){var i=Inspect(t);if(i!=null)return i;if(t.GetComponent<VRCAvatarDescriptor>())break;}return null;}

    // ------------------------------------------------------------------ settings window
    static float Get(Material m,string p,float d){return m && m.HasProperty(p)?m.GetFloat(p):d;}
    void Load(Transform t){
        selected=t;installed=Find(t);status="";warning="";if(installed==null)return;
        var m=installed.renderer.sharedMaterial;float scale=UniformScale(installed.renderer.transform);var d=new Values();
        v=new Values();
        v.reach=Get(m,"_Reach",d.reach)*scale;
        v.fingerNear=installed.touchFinger?installed.touchFinger.radius*UniformScale(installed.touchFinger.transform):Get(m,"_LK_Near",d.fingerNear)*scale;
        v.mouthNear=installed.touchMouth?installed.touchMouth.radius*UniformScale(installed.touchMouth.transform):Get(m,"_LK_NearMouth",d.mouthNear)*scale;
        v.spsNear=installed.touchSps?installed.touchSps.radius*UniformScale(installed.touchSps.transform):Get(m,"_LK_NearSps",d.spsNear)*scale;
        v.thread=Get(m,"_Radius",d.thread)*scale;v.bead=Get(m,"_BeadRadius",d.bead)*scale;v.droop=Get(m,"_Sag",d.droop)*scale;
        v.highlight=Get(m,"_Highlight",d.highlight);v.variation=Get(m,"_Variation",d.variation);
        v.tint=m&&m.HasProperty("_Color")?m.GetColor("_Color"):d.tint;
        v.armDelay=Get(m,"_LK_ArmDelay",d.armDelay);v.duration=Get(m,"_LK_Duration",d.duration);if(v.duration<=0)v.duration=d.duration;
        v.breathDelay=Get(m,"_LK_BreathDelay",d.breathDelay);v.cooldown=Get(m,"_LK_Cooldown",d.cooldown);if(v.cooldown<=0)v.cooldown=d.cooldown;v.breakEnd=Get(m,"_LK_Break",1)>.5f;
        var i=installed;
        v.breath=i.breath!=null;
        var chop=HeadChopTargets(i.root);
        v.strandFirstPerson=chop==null||chop.Contains(i.renderer.transform);
        v.breathFirstPerson=chop!=null&&i.breath&&chop.Contains(i.breath.transform);
        v.sps=i.sps && i.sps.enabled && i.sps.gameObject.activeSelf;v.ownSps=i.sps && i.sps.allowSelf;
        v.channels=i.sps?string.Join(", ",i.sps.collisionTags.Where(x=>x.StartsWith("SPS/Socket/",StringComparison.Ordinal)).Select(x=>x.Substring(11))):"head";
        if(string.IsNullOrWhiteSpace(v.channels))v.channels="head";
        v.plugs=!i.plug || (i.plug.enabled && i.plug.gameObject.activeSelf);v.ownPlugs=i.plug && i.plug.allowSelf;
        v.plugChannels=i.plug?string.Join(", ",i.plug.collisionTags.Where(x=>x.StartsWith("SPS/Plug/",StringComparison.Ordinal)).Select(x=>x.Substring(9))):"_public";
        if(string.IsNullOrWhiteSpace(v.plugChannels))v.plugChannels="_public";
        v.legacyTags=i.mouth.collisionTags.Any(x=>x.StartsWith("superneko.realkiss."));
        var notes=new List<string>();
        if(v.thread>.0006f||v.tint.a<.25f&&v.tint.r<.9f)notes.Add("This mouth still uses the thick pre-0.1.10 look. Click 'Reset zones, look and timing to original-like preset', then Apply.");
        if(i.touchMouth==null)notes.Add("Older mouth detected: Apply once to add separate touch receivers.");
        if(v.fingerNear<.04f)notes.Add("Finger activation is only "+(v.fingerNear*100).ToString("0.0")+" cm. The preset uses "+(d.fingerNear*100).ToString("0.0")+" cm, matching the original.");
        if(v.spsNear<.025f&&(v.sps||v.plugs))notes.Add("SPS activation is only "+(v.spsNear*100).ToString("0.0")+" cm. The preset uses "+(d.spsNear*100).ToString("0")+" cm.");
        if(v.mouthNear<.03f)notes.Add("Mouth-to-mouth activation is only "+(v.mouthNear*100).ToString("0.0")+" cm. The preset uses "+(d.mouthNear*100).ToString("0")+" cm so different head shapes still connect.");
        if(i.plug&&i.touchPlugRelease==null)notes.Add("Apply once to upgrade SPS plugs: release band, tolerant arming and plug priority over the finger.");
        if(i.leaderSender==null||i.peerLeader==null)notes.Add("Apply once to add mouth-to-mouth leader election (prevents double strands between two Lightless Kiss users).");
        if(!(i.mesh.sharedMesh&&i.mesh.sharedMesh.name.StartsWith("Lightless Kiss procedural strand 0.",StringComparison.Ordinal)))notes.Add("Apply once to upgrade: the lifetime then starts when you separate, breath puffs are added and the strand stays visible in first person.");
        warning=string.Join("\n",notes);
    }
    void OnGUI(){
        scroll=EditorGUILayout.BeginScrollView(scroll);
        if(!SdkSupported()){EditorGUILayout.HelpBox(OldSdkMessage,MessageType.Error);EditorGUILayout.EndScrollView();return;}
        EditorGUILayout.HelpBox("Lightless Kiss "+Version+". Drag the mouth and activator prefabs into the avatar hierarchy and move their markers to the lips and fingertip. This window is only for optional settings.",MessageType.Info);
        if(GUILayout.Button("Locate prefabs in Project"))EditorApplication.delayCall+=Locate;
        var t=(Transform)EditorGUILayout.ObjectField("Mouth instance",selected,typeof(Transform),true);if(t!=selected)Load(t);
        if(GUILayout.Button("Use selected mouth"))Load(Selection.activeTransform);
        if(installed==null||!installed.root){EditorGUILayout.HelpBox("Select an installed mouth or one of its child objects.",MessageType.None);EditorGUILayout.EndScrollView();return;}
        if(EditorUtility.IsPersistent(installed.root)){EditorGUILayout.HelpBox("Select a scene instance, not the prefab asset. Settings are per avatar.",MessageType.Info);EditorGUILayout.EndScrollView();return;}
        if(!string.IsNullOrEmpty(warning))EditorGUILayout.HelpBox(warning,MessageType.Warning);

        EditorGUILayout.LabelField("Reach and activation",EditorStyles.boldLabel);
        v.reach=EditorGUILayout.Slider("Maximum reach (m)",v.reach,.08f,1f);
        v.mouthNear=EditorGUILayout.Slider("Mouth-to-mouth zone (m)",v.mouthNear,.01f,.08f);
        v.fingerNear=EditorGUILayout.Slider("Finger zone (m)",v.fingerNear,.005f,.08f);
        v.spsNear=EditorGUILayout.Slider("SPS zone (m)",v.spsNear,.005f,.08f);
        v.armDelay=EditorGUILayout.Slider("Hold before arming (s)",v.armDelay,0f,2.5f);
        EditorGUILayout.HelpBox("Zones default to the original's contact sizes (~6 cm centre distance for mouth and finger). Touch inside a zone and hold for the arming time; small wobble up to 1.4x the zone does not reset it. Contact can then be held indefinitely; the lifetime starts when the target leaves 1.4x the zone. Touching again resets it. The reach only tracks; it never activates. Mouth-to-mouth between two Lightless Kiss users elects one side to draw the strand, and may arm up to ~0.5 s earlier.",MessageType.None);

        EditorGUILayout.LabelField("Look",EditorStyles.boldLabel);
        v.thread=EditorGUILayout.Slider("Thread radius (mm)",v.thread*1000,.05f,1.5f)/1000;
        v.bead=EditorGUILayout.Slider("End droplet radius (mm)",v.bead*1000,.1f,3f)/1000;
        v.tint=EditorGUILayout.ColorField("Tint / base opacity",v.tint);
        v.highlight=EditorGUILayout.Slider("Highlight strength",v.highlight,0f,8f);
        v.variation=EditorGUILayout.Slider("Thickness variation",v.variation,0f,.5f);
        v.droop=EditorGUILayout.Slider("Maximum droop (m)",v.droop,0f,.12f);

        EditorGUILayout.LabelField("Timing",EditorStyles.boldLabel);
        v.duration=EditorGUILayout.Slider("Lifetime after separation (s)",v.duration,1f,12f);
        v.cooldown=EditorGUILayout.Slider("Cooldown (s)",v.cooldown,.1f,5f);
        v.breakEnd=EditorGUILayout.Toggle("Break before fading",v.breakEnd);

        EditorGUILayout.LabelField("Breath and first person",EditorStyles.boldLabel);
        v.breath=EditorGUILayout.Toggle("Breath puffs",v.breath);
        using(new EditorGUI.DisabledScope(!v.breath)){
            v.breathDelay=EditorGUILayout.Slider("Breath delay after separating (s)",v.breathDelay,0f,3f);
            v.breathFirstPerson=EditorGUILayout.Toggle("Breath visible in first person",v.breathFirstPerson);
        }
        EditorGUILayout.HelpBox("Breath puffs are emitted only after a separation. Touching again hides any puffs still in the air.",MessageType.None);
        v.strandFirstPerson=EditorGUILayout.Toggle("Strand visible in first person",v.strandFirstPerson);
        if(GUILayout.Button("Reset zones, look and timing to original-like preset")){v.ResetLookAndTiming();status="Preset loaded. Click Apply settings to install it.";}

        EditorGUILayout.LabelField("Inputs",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("The Lightless Kiss expression submenu starts with normal kissing ON and SPS Activation OFF. Socket and plug switches start ON but require SPS Activation. Menu switches are saved.",MessageType.None);
        v.sps=EditorGUILayout.Toggle("Include SPS3 sockets",v.sps);
        if(v.sps){v.channels=EditorGUILayout.TextField("Socket channels",v.channels);v.ownSps=EditorGUILayout.Toggle("Allow own SPS3 sockets",v.ownSps);}
        v.plugs=EditorGUILayout.Toggle("Include SPS3 plugs",v.plugs);
        if(v.plugs){v.plugChannels=EditorGUILayout.TextField("Plug channels",v.plugChannels);v.ownPlugs=EditorGUILayout.Toggle("Allow own SPS3 plugs",v.ownPlugs);
            EditorGUILayout.HelpBox("Public plugs use _public. Activation uses the plug's shaft-shaped contact (touch anywhere along it within the SPS zone; release at 1.4x). A touching plug takes priority over the finger. Testing your own plug needs 'Allow own SPS3 plugs'. The strand ends at the plug's straight (undeformed) tip.",MessageType.None);}
        v.legacyTags=EditorGUILayout.Toggle("Listen to original RKS tags",v.legacyTags);
        EditorGUILayout.HelpBox("On by default: original RKS mouths and activators can start your strand, at the same distances as Lightless Kiss. One-way: their RKS cannot react to you without lights.",MessageType.None);
        EditorGUILayout.HelpBox("Armature Link is edited directly on the prefab instance in the Inspector. The avatar FX and expression menu are never changed. Parameter IDs are kept, so saved menu choices survive Apply.",MessageType.None);
        using(new EditorGUI.DisabledScope(pending)){if(GUILayout.Button("Apply settings")){pending=true;EditorApplication.delayCall+=ApplyDelayed;}}
        if(!string.IsNullOrEmpty(status))EditorGUILayout.HelpBox(status,MessageType.Info);
        EditorGUILayout.EndScrollView();
    }
    void ApplyDelayed(){if(!this)return;Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();try{var note=Apply();AssetDatabase.SaveAssets();Undo.CollapseUndoOperations(group);status="Settings applied. Original avatar FX untouched."+(note!=null?"\n"+note:"");}catch(Exception e){Undo.RevertAllDownToGroup(group);status=e.Message;Debug.LogException(e);}finally{pending=false;Repaint();}}

    // ------------------------------------------------------------------ SDK compatibility
    // Material Contacts arrived in VRChat SDK 3.10.6. Its receiver fields are accessed by name,
    // so this script still compiles on older SDKs and can tell the user what to update.
    const string OldSdkMessage="Lightless Kiss needs VRChat SDK 3.10.6 or newer (Material Contacts). "+
        "Open this project in the VRChat Creator Companion > Manage Project and update 'VRChat SDK - Base' and "+
        "'VRChat SDK - Avatars', then reopen Unity. The shader error about VRCContacts.cginc also goes away after updating.";
    const System.Reflection.BindingFlags MCFlags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
    static bool? sdkSupported;
    static bool SdkSupported(){
        if(sdkSupported==null){var t=typeof(VRCContactReceiver);sdkSupported=new[]{"shaderTargetRenderers","separateShaderParameter","writeToMaterials"}.All(n=>FindMember(t,n)!=null);}
        return sdkSupported.Value;
    }
    static void ReportOldSdk(bool onLoad){
        Debug.LogError(OldSdkMessage);
        if(onLoad&&SessionState.GetBool("LightlessKiss.OldSdkShown",false))return;
        SessionState.SetBool("LightlessKiss.OldSdkShown",true);
        EditorUtility.DisplayDialog("Lightless Kiss: update the VRChat SDK",OldSdkMessage,"OK");
    }
    static System.Reflection.MemberInfo FindMember(Type t,string name){
        for(;t!=null;t=t.BaseType){var f=t.GetField(name,MCFlags);if(f!=null)return f;var p=t.GetProperty(name,MCFlags);if(p!=null)return p;}
        return null;
    }
    static object GetMC(object o,string name){
        var m=FindMember(o.GetType(),name);
        if(m is System.Reflection.FieldInfo f)return f.GetValue(o);
        if(m is System.Reflection.PropertyInfo p)return p.GetValue(o);
        return null;
    }
    static void SetMC(object o,string name,object value){
        var m=FindMember(o.GetType(),name);
        if(m is System.Reflection.FieldInfo f){f.SetValue(o,value);return;}
        if(m is System.Reflection.PropertyInfo p&&p.CanWrite){p.SetValue(o,value);return;}
        throw new Exception(OldSdkMessage);
    }
    static bool WritesMaterials(VRCContactReceiver c){return GetMC(c,"writeToMaterials") is bool b&&b;}
    static string ShaderProp(VRCContactReceiver c){return GetMC(c,"separateShaderParameter") as string;}
    static bool TargetsRenderer(VRCContactReceiver c,Renderer r){return GetMC(c,"shaderTargetRenderers") is System.Collections.IEnumerable e&&e.Cast<object>().Any(x=>ReferenceEquals(x,r));}

    // ------------------------------------------------------------------ helpers
    static float UniformScale(Transform t){var s=t.lossyScale;return Mathf.Max(.0001f,Mathf.Abs(s.x));}
    static float CheckedScale(Transform t){var s=t.lossyScale;float x=UniformScale(t);if(Mathf.Abs(Mathf.Abs(s.y)-x)>x*.03f||Mathf.Abs(Mathf.Abs(s.z)-x)>x*.03f)throw new Exception("Use approximately uniform scale on the mouth prefab.");return x;}
    static string outFolder=Folder;
    static void EnsureFolder(string path){
        if(AssetDatabase.IsValidFolder(path))return;
        int k=path.LastIndexOf('/');var parent=path.Substring(0,k);EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(k+1));
    }
    static void UseFolder(string path){EnsureFolder(path);outFolder=path;}
    static string AssetPath(string name,string ext){return AssetDatabase.GenerateUniqueAssetPath(outFolder+"/"+name+ext);}
    static GameObject Child(Transform p,string name){var g=new GameObject(name);g.transform.SetParent(p,false);return g;}
    static void Record(UnityEngine.Object o){Undo.RecordObject(o,"Lightless Kiss settings");}
    static void Dirty(UnityEngine.Object o){EditorUtility.SetDirty(o);PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
    static void Sender(GameObject g,List<string> tags,float scale){var c=g.AddComponent<VRCContactSender>();c.shapeType=ContactBase.ShapeType.Sphere;c.radius=.002f/scale;c.position=Vector3.zero;c.collisionTags=tags;c.localOnly=false;EditorUtility.SetDirty(c);}
    static void Receiver(GameObject g,Renderer r,string prop,string parameter,List<string> tags,bool self,float radius){var c=g.AddComponent<VRCContactReceiver>();c.shapeType=ContactBase.ShapeType.Sphere;c.radius=radius;c.position=Vector3.zero;c.receiverType=ContactReceiver.ReceiverType.Proximity;c.allowOthers=true;c.allowSelf=self;c.localOnly=false;c.parameter=parameter;SetMC(c,"separateShaderParameter",prop);SetMC(c,"writeToMaterials",true);SetMC(c,"writeToMaterialsContactTags",false);SetMC(c,"shaderTargetRenderers",new Renderer[]{r});c.collisionTags=tags;EditorUtility.SetDirty(c);}
    static void AddBoneLink(GameObject root,HumanBodyBones bone){
        var link=CreateFury(root,"CreateArmatureLink");
        // Prefer the public overload accepting a humanoid bone; never use an object reference to a temporary scene anchor.
        var method=link.GetType().GetMethod("LinkTo",new[]{typeof(HumanBodyBones),typeof(string)});
        if(method!=null)ApiCall(link,"LinkTo",new[]{typeof(HumanBodyBones),typeof(string)},bone,"");
        else ApiCall(link,"LinkTo",new[]{typeof(HumanBodyBones)},bone);
        ApiCall(link,"SetRecursive",new[]{typeof(bool)},false);ApiCall(link,"SetAlign",new[]{typeof(bool)},false);
    }
    static void ConfigureStrandRenderer(MeshRenderer r){
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.BlendProbes;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.allowOcclusionWhenDynamic=false;
    }
    static void WriteMaterial(Material mat,float scale,Values v){
        mat.SetColor("_Color",v.tint);
        mat.SetFloat("_Reach",v.reach/scale);mat.SetFloat("_Radius",v.thread/scale);mat.SetFloat("_BeadRadius",v.bead/scale);
        mat.SetFloat("_Sag",v.droop/scale);mat.SetFloat("_Highlight",v.highlight);mat.SetFloat("_Variation",v.variation);
        mat.SetFloat("_LK_RefScale",scale);mat.SetFloat("_LK_Near",v.fingerNear/scale);mat.SetFloat("_LK_NearMouth",v.mouthNear/scale);mat.SetFloat("_LK_NearSps",v.spsNear/scale);mat.SetFloat("_LK_Duration",v.duration);
        mat.SetFloat("_LK_Cooldown",v.cooldown);mat.SetFloat("_LK_ArmDelay",v.armDelay);mat.SetFloat("_LK_BreathDelay",v.breathDelay);mat.SetFloat("_LK_Break",v.breakEnd?1:0);mat.SetFloat("_LK_Preset",2);
        foreach(var n in AllNames)mat.SetFloat("_Arm"+n,0);
        mat.SetFloat("_Droop",0);mat.SetFloat("_RadiusMul",1);mat.SetFloat("_AlphaMul",1);mat.SetFloat("_Break",0);
        mat.renderQueue=-1;
    }

    // ------------------------------------------------------------------ prefab generation
    static void GenerateMissing(){
        FuryApi();var shader=Shader.Find(StrandShader);if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Strand shader missing or has compilation errors. Check SDK and console.");
        var breathShader=Shader.Find(BreathShader);if(!breathShader||ShaderUtil.ShaderHasError(breathShader))throw new Exception("Breath shader missing or has compilation errors.");
        UseFolder(Folder+"/Prefab v"+Version);
        // Create in an isolated preview scene so the user's avatar and open scene are untouched.
        var scene=EditorSceneManager.NewPreviewScene();
        try{
            if(!AssetDatabase.LoadAssetAtPath<GameObject>(MouthPath)){
                var v=new Values();
                var root=new GameObject("Lightless Kiss Mouth");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                string prefix=StablePrefix;var g=Child(root.transform,"Strand");
                var mesh=BuildMesh(v.reach,v.droop);AssetDatabase.CreateAsset(mesh,AssetPath("Mouth Mesh",".asset"));g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();ConfigureStrandRenderer(r);
                var mat=new Material(shader);WriteMaterial(mat,1,v);AssetDatabase.CreateAsset(mat,AssetPath("Mouth Material",".mat"));r.sharedMaterial=mat;
                Sender(Child(root.transform,"Mouth Sender"),new List<string>{MouthTag},1);
                var legacyMouth=new List<string>{"superneko.realkiss.contact.mouth","superneko.realkiss.contact.mouth.remoteonly"};var legacyFinger=new List<string>{"superneko.realkiss.contact.activator"};
                var mTrack=new List<string>{MouthTag};var fTrack=new List<string>{FingerTag};if(v.legacyTags){mTrack.AddRange(legacyMouth);fTrack.AddRange(legacyFinger);}
                Receiver(Child(root.transform,"Mouth Receiver"),r,"LK_Mouth",prefix+"_Mouth",mTrack,false,v.reach);
                Receiver(Child(root.transform,"Activator Receiver"),r,"LK_Finger",prefix+"_Finger",fTrack,true,v.reach);
                Receiver(Child(root.transform,"SPS3 Receiver"),r,"LK_Sps",prefix+"_Sps",new List<string>{"SPS/Socket/head"},false,v.reach);
                Receiver(Child(root.transform,"SPS3 Plug Receiver"),r,"LK_Plug",prefix+"_Plug",new List<string>{"SPS/Plug/_public"},false,v.reach);
                ConfigureTouch(root.transform,null,"Plug",new List<string>{PlugCloseTag},false,v.spsNear,prefix,true);
                ConfigureTouch(root.transform,null,"PlugRelease",new List<string>{PlugCloseTag},false,v.spsNear*PlugReleaseFactor,prefix,true);
                ConfigureTouch(root.transform,null,"Mouth",new List<string>{MouthTag},false,v.mouthNear,prefix,true);
                ConfigureTouch(root.transform,null,"Finger",new List<string>{FingerTag},true,v.fingerNear,prefix,true);
                ConfigureTouch(root.transform,null,"Sps",new List<string>{"SPS/Socket/head"},false,v.spsNear,prefix,true);
                if(v.legacyTags){
                    ConfigureTouch(root.transform,null,"MouthRks",legacyMouth,false,Mathf.Max(.005f,v.mouthNear-LegacySenderExtra),prefix,true);
                    ConfigureTouch(root.transform,null,"FingerRks",legacyFinger,true,Mathf.Max(.005f,v.fingerNear-LegacySenderExtra),prefix,true);
                }
                var leader=Child(root.transform,"Leader Sender");Sender(leader,new List<string>{LeaderTag},1);leader.SetActive(false);
                ConfigurePeerLeader(root.transform,null,v.mouthNear,prefix);
                var breath=CreateBreath(root.transform,1,false);
                var chopNote=ConfigureHeadChop(root.transform,new[]{g.transform},false);if(chopNote!=null)Debug.LogWarning("Lightless Kiss: "+chopNote);
                InstallFullController(root.transform,r,breath,prefix,AllNames,v,v.legacyTags);
                AddBoneLink(root,HumanBodyBones.Head);
                if(!PrefabUtility.SaveAsPrefabAsset(root,MouthPath))throw new Exception("Could not save mouth prefab.");
            }
            if(!AssetDatabase.LoadAssetAtPath<GameObject>(FingerPath)){
                var root=new GameObject("Lightless Kiss Activator");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                Sender(root,new List<string>{FingerTag},1);AddBoneLink(root,HumanBodyBones.RightIndexDistal);
                if(!PrefabUtility.SaveAsPrefabAsset(root,FingerPath))throw new Exception("Could not save activator prefab.");
            }
            AssetDatabase.SaveAssets();Debug.Log("Lightless Kiss "+Version+" prefabs ready: "+PrefabFolder);
        }finally{EditorSceneManager.ClosePreviewScene(scene);outFolder=Folder;}
    }
    static VRCContactReceiver ConfigureTouch(Transform root,VRCContactReceiver c,string n,List<string> tags,bool self,float near,string prefix,bool enabled){
        if(!c){var g=Child(root,"Touch "+n);if(!EditorSceneManager.IsPreviewScene(g.scene)){Undo.RegisterCreatedObjectUndo(g,"Add close touch receiver");c=Undo.AddComponent<VRCContactReceiver>(g);}else c=g.AddComponent<VRCContactReceiver>();}
        Record(c);c.shapeType=ContactBase.ShapeType.Sphere;c.position=Vector3.zero;c.radius=near/CheckedScale(c.transform);
        c.receiverType=ContactReceiver.ReceiverType.Constant;c.allowOthers=true;c.allowSelf=self;c.localOnly=false;
        c.parameter=enabled?prefix+"_Touch"+n:"";c.collisionTags=new List<string>(tags);SetMC(c,"writeToMaterials",false);c.enabled=enabled;Dirty(c);return c;
    }
    static float PeerLeaderRadius(float mouthNear){return mouthNear*1.6f+.01f;}
    static VRCContactReceiver ConfigurePeerLeader(Transform root,VRCContactReceiver c,float mouthNear,string prefix){
        if(!c){var g=Child(root,"Peer Leader Receiver");if(!EditorSceneManager.IsPreviewScene(g.scene)){Undo.RegisterCreatedObjectUndo(g,"Add leader receiver");c=Undo.AddComponent<VRCContactReceiver>(g);}else c=g.AddComponent<VRCContactReceiver>();}
        Record(c);c.shapeType=ContactBase.ShapeType.Sphere;c.position=Vector3.zero;c.radius=PeerLeaderRadius(mouthNear)/CheckedScale(c.transform);
        c.receiverType=ContactReceiver.ReceiverType.Constant;c.allowOthers=true;c.allowSelf=false;c.localOnly=false;
        c.parameter=prefix+"_PeerLeader";c.collisionTags=new List<string>{LeaderTag};SetMC(c,"writeToMaterials",false);c.enabled=true;Dirty(c);return c;
    }
    static void SetReceiver(VRCContactReceiver c,List<string> tags,bool self,float radius,string parameter){Record(c);c.radius=radius/CheckedScale(c.transform);c.collisionTags=tags;c.allowSelf=self;c.parameter=parameter;Dirty(c);}

    // ------------------------------------------------------------------ apply to an installation
    string Apply(){
        var i=installed;if(i==null||!i.root||EditorUtility.IsPersistent(i.root))throw new Exception("Select a mouth instance in the scene.");
        if(!i.root.GetComponentInParent<VRCAvatarDescriptor>())throw new Exception("Place the mouth under an avatar first.");
        if(Mathf.Max(v.mouthNear,Mathf.Max(v.fingerNear,v.spsNear))*1.6f>=v.reach)throw new Exception("Activation zones must be well below maximum reach.");
        var tags=v.channels.Split(',').Select(x=>x.Trim().ToLowerInvariant()).Where(x=>x.Length>0).Distinct().Select(x=>"SPS/Socket/"+x).ToList();if(v.sps&&(tags.Count==0||tags.Count>16))throw new Exception("Specify 1–16 SPS3 channels.");
        var plugTags=v.plugChannels.Split(',').Select(x=>x.Trim().ToLowerInvariant()).Where(x=>x.Length>0).Distinct().Select(x=>"SPS/Plug/"+x).ToList();
        if(v.plugs&&(plugTags.Count==0||plugTags.Count>16))throw new Exception("Specify 1–16 SPS3 plug channels.");
        if(!Shader.Find(BreathShader))throw new Exception("Breath shader missing. Re-import the Lightless Kiss folder.");
        float scale=CheckedScale(i.renderer.transform);var old=OwnParameters(i);var owned=OwnFury(i);
        if(old.Length>0 && (owned.Length!=1 || old.Any(x=>!IsOwnParameter(x))))throw new Exception("Expected one generated VRCFury Full Controller. Use the new mouth prefab instead of migrating old installations.");
        FuryApi();
        // Keep existing parameter IDs so saved menu choices and synced values survive.
        string prefix=old.Select(x=>x.Substring(0,StablePrefix.Length)).FirstOrDefault()??StablePrefix;
        UseFolder(Folder+"/Applied/"+System.Text.RegularExpressions.Regex.Replace(i.root.name,@"[^A-Za-z0-9 _\-]","_").Trim()+" "+DateTime.Now.ToString("yyyy-MM-dd HHmmss"));
        try{
            var mat=new Material(i.renderer.sharedMaterial){shader=Shader.Find(StrandShader)};WriteMaterial(mat,scale,v);AssetDatabase.CreateAsset(mat,AssetPath("Instance Material",".mat"));
            var mesh=BuildMesh(v.reach/scale,v.droop/scale);AssetDatabase.CreateAsset(mesh,AssetPath("Instance Mesh",".asset"));
            Record(i.renderer);i.renderer.sharedMaterial=mat;ConfigureStrandRenderer(i.renderer);Dirty(i.renderer);Record(i.mesh);i.mesh.sharedMesh=mesh;Dirty(i.mesh);
            var legacyMouth=new List<string>{"superneko.realkiss.contact.mouth","superneko.realkiss.contact.mouth.remoteonly"};var legacyFinger=new List<string>{"superneko.realkiss.contact.activator"};
            var mTags=new List<string>{MouthTag};var fTags=new List<string>{FingerTag};if(v.legacyTags){mTags.AddRange(legacyMouth);fTags.AddRange(legacyFinger);}
            SetReceiver(i.mouth,mTags,false,v.reach,prefix+"_Mouth");SetReceiver(i.finger,fTags,true,v.reach,prefix+"_Finger");
            if(!i.sps){var g=Child(i.root,"SPS3 Receiver");Undo.RegisterCreatedObjectUndo(g,"Create SPS3 receiver");Receiver(g,i.renderer,"LK_Sps","",tags,v.ownSps,v.reach/CheckedScale(g.transform));i.sps=g.GetComponent<VRCContactReceiver>();}
            SetReceiver(i.sps,tags,v.ownSps,v.reach,v.sps?prefix+"_Sps":"");Record(i.sps);i.sps.enabled=v.sps;Dirty(i.sps);
            if(!i.plug){var g=Child(i.root,"SPS3 Plug Receiver");Undo.RegisterCreatedObjectUndo(g,"Create SPS3 plug receiver");Receiver(g,i.renderer,"LK_Plug","",plugTags,v.ownPlugs,v.reach/CheckedScale(g.transform));i.plug=g.GetComponent<VRCContactReceiver>();}
            SetReceiver(i.plug,plugTags,v.ownPlugs,v.reach,v.plugs?prefix+"_Plug":"");Record(i.plug);i.plug.enabled=v.plugs;Dirty(i.plug);
            ConfigureTouch(i.root,i.touchPlug,"Plug",new List<string>{PlugCloseTag},v.ownPlugs,v.spsNear,prefix,v.plugs);
            i.touchPlugRelease=ConfigureTouch(i.root,i.touchPlugRelease,"PlugRelease",new List<string>{PlugCloseTag},v.ownPlugs,v.spsNear*PlugReleaseFactor,prefix,v.plugs);
            ConfigureTouch(i.root,i.touchMouth,"Mouth",new List<string>{MouthTag},false,v.mouthNear,prefix,true);
            ConfigureTouch(i.root,i.touchFinger,"Finger",new List<string>{FingerTag},true,v.fingerNear,prefix,true);
            ConfigureTouch(i.root,i.touchSps,"Sps",tags,v.ownSps,v.spsNear,prefix,v.sps);
            // Legacy RKS touch: separate receivers, shrunk by the larger RKS sender size.
            if(v.legacyTags||i.touchMouthRks)ConfigureTouch(i.root,i.touchMouthRks,"MouthRks",legacyMouth,false,Mathf.Max(.005f,v.mouthNear-LegacySenderExtra),prefix,v.legacyTags);
            if(v.legacyTags||i.touchFingerRks)ConfigureTouch(i.root,i.touchFingerRks,"FingerRks",legacyFinger,true,Mathf.Max(.005f,v.fingerNear-LegacySenderExtra),prefix,v.legacyTags);
            if(!i.leaderSender){var g=Child(i.root,"Leader Sender");Undo.RegisterCreatedObjectUndo(g,"Add leader sender");Sender(g,new List<string>{LeaderTag},CheckedScale(g.transform));g.SetActive(false);i.leaderSender=g.GetComponent<VRCContactSender>();}
            i.peerLeader=ConfigurePeerLeader(i.root,i.peerLeader,v.mouthNear,prefix);
            if(v.breath){if(i.breath)ConfigureBreath(i.breath,UniformScale(i.breath.transform));else i.breath=CreateBreath(i.root,UniformScale(i.root),true);}
            else if(i.breath){Undo.DestroyObjectImmediate(i.breath.gameObject);i.breath=null;}
            var keep=new List<Transform>();if(v.strandFirstPerson)keep.Add(i.renderer.transform);if(v.breath&&v.breathFirstPerson&&i.breath)keep.Add(i.breath.transform);
            var note=ConfigureHeadChop(i.root,keep.ToArray(),true);
            foreach(var f in owned)Undo.DestroyObjectImmediate(f);
            InstallFullController(i.root,i.renderer,i.breath,prefix,AllNames.Where(n=>n=="Sps"?v.sps:n=="Plug"?v.plugs:true).ToArray(),v,v.legacyTags);
            EditorSceneManager.MarkSceneDirty(i.root.gameObject.scene);
            var keepValues=v;Load(i.root);v=keepValues;warning="";
            return note;
        }finally{outFolder=Folder;}
    }

    // ------------------------------------------------------------------ breath
    static Texture2D BreathTexture(){
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(BreathTexturePath);if(tex)return tex;
        EnsureFolder(SharedFolder);
        // Four soft, independently generated smoke puffs in a 2x2 flipbook (alpha = density).
        const int tile=128,size=256;
        tex=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Lightless Kiss breath puffs",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
        var px=new Color32[size*size];
        for(int ty=0;ty<2;ty++)for(int tx=0;tx<2;tx++){
            int frame=tx+(1-ty)*2;int seed=17+frame*31;float spread=1f+frame*.12f;
            for(int y=0;y<tile;y++)for(int x=0;x<tile;x++){
                float u=(x+.5f)/tile*2-1,w=(y+.5f)/tile*2-1;float r=Mathf.Sqrt(u*u+w*w)*spread;
                float n=Fbm(u*2.4f+seed*.37f,w*2.4f-seed*.21f,seed);
                float warp=r+(n-.5f)*.4f;
                float falloff=Smooth(1-Mathf.InverseLerp(.15f,.92f,warp));
                float density=falloff*(.35f+.65f*n)*(1-.15f*frame);
                byte a=(byte)Mathf.RoundToInt(Mathf.Clamp01(density*.95f)*255);
                px[(ty*tile+y)*size+tx*tile+x]=new Color32(255,255,255,a);
            }
        }
        tex.SetPixels32(px);tex.Apply(true,false);
        AssetDatabase.CreateAsset(tex,BreathTexturePath);return tex;
    }
    static float Smooth(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
    static float Hash(int x,int y,int s){unchecked{uint h=(uint)(x*374761393+y*668265263+s*1442695041);h=(h^(h>>13))*1274126177u;h^=h>>16;return (h&0xffffff)/(float)0x1000000;}}
    static float ValueNoise(float x,float y,int s){
        int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);float fx=x-ix,fy=y-iy;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
        float a=Hash(ix,iy,s),b=Hash(ix+1,iy,s),c=Hash(ix,iy+1,s),d=Hash(ix+1,iy+1,s);
        return Mathf.Lerp(Mathf.Lerp(a,b,fx),Mathf.Lerp(c,d,fx),fy);
    }
    static float Fbm(float x,float y,int s){float sum=0,amp=.5f,norm=0;for(int o=0;o<4;o++){sum+=ValueNoise(x,y,s+o*101)*amp;norm+=amp;x*=2.03f;y*=2.03f;amp*=.5f;}return sum/norm;}
    const float BreathAlpha=1f; // value of the breath shader's _Fade when visible
    static Material BreathMaterial(){
        var mat=AssetDatabase.LoadAssetAtPath<Material>(BreathMaterialPath);
        if(mat){if(mat.shader&&mat.shader.name==BreathShader){mat.SetColor("_Color",new Color(1,1,1,.22f));mat.SetFloat("_Fade",1);EditorUtility.SetDirty(mat);}return mat;}
        EnsureFolder(SharedFolder);
        mat=new Material(Shader.Find(BreathShader)){name="Lightless Kiss breath"};mat.SetTexture("_MainTex",BreathTexture());
        AssetDatabase.CreateAsset(mat,BreathMaterialPath);return mat;
    }
    static ParticleSystem CreateBreath(Transform root,float scale,bool undo){
        var g=Child(root,"Breath");g.transform.localPosition=new Vector3(0,0,.018f/Mathf.Max(.0001f,scale));
        if(undo)Undo.RegisterCreatedObjectUndo(g,"Add Lightless Kiss breath");
        var ps=g.AddComponent<ParticleSystem>();ConfigureBreath(ps,UniformScale(g.transform));return ps;
    }
    // Reference timing: ~5 s puffs, ~7 cm, fade in to ~1/3 of life then out, a few puffs right
    // after arming. Unlike the reference, the object stays active and only the emission rate
    // is animated, so puffs never pop when an interaction ends.
    static void ConfigureBreath(ParticleSystem ps,float scale){
        var r=ps.GetComponent<ParticleSystemRenderer>();Record(ps);if(r)Record(r);
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        float s=1/Mathf.Max(.0001f,scale);
        var main=ps.main;main.duration=7;main.loop=true;main.prewarm=false;main.playOnAwake=true;
        main.startLifetime=new ParticleSystem.MinMaxCurve(4f,5f);main.startSpeed=0f;
        main.startSize=new ParticleSystem.MinMaxCurve(.055f*s,.075f*s);main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
        main.startColor=new ParticleSystem.MinMaxGradient(Color.white);main.gravityModifier=-.0004f;
        main.simulationSpace=ParticleSystemSimulationSpace.World;main.scalingMode=ParticleSystemScalingMode.Hierarchy;main.maxParticles=24;
        var em=ps.emission;em.enabled=true;em.rateOverTime=0f;em.rateOverDistance=0f;
        var sh=ps.shape;sh.enabled=true;sh.shapeType=ParticleSystemShapeType.Sphere;sh.radius=.003f*s;
        var vel=ps.velocityOverLifetime;vel.enabled=true;vel.space=ParticleSystemSimulationSpace.Local;
        vel.x=new ParticleSystem.MinMaxCurve(0f);vel.y=new ParticleSystem.MinMaxCurve(.002f);vel.z=new ParticleSystem.MinMaxCurve(.006f);
        var col=ps.colorOverLifetime;col.enabled=true;var gr=new Gradient();
        gr.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.32f),new GradientAlphaKey(0,1)});
        col.color=new ParticleSystem.MinMaxGradient(gr);
        var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0,.55f,.9f,.9f),new Keyframe(1,1,.2f,.2f)));
        var rot=ps.rotationOverLifetime;rot.enabled=true;rot.z=new ParticleSystem.MinMaxCurve(-.25f,.25f);
        var tsa=ps.textureSheetAnimation;tsa.enabled=true;tsa.mode=ParticleSystemAnimationMode.Grid;tsa.numTilesX=2;tsa.numTilesY=2;
        tsa.animation=ParticleSystemAnimationType.WholeSheet;tsa.frameOverTime=new ParticleSystem.MinMaxCurve(.9999f,AnimationCurve.Linear(0,0,1,1));tsa.cycleCount=1;
        if(r){r.renderMode=ParticleSystemRenderMode.Billboard;r.sharedMaterial=BreathMaterial();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.maxParticleSize=.5f;r.sortMode=ParticleSystemSortMode.None;r.allowOcclusionWhenDynamic=false;Dirty(r);}
        Dirty(ps);
    }

    // ------------------------------------------------------------------ first-person visibility
    // VRChat shrinks the Head bone and everything under it in first person. VRC Head Chop
    // restores chosen transforms. Fields are written through SerializedObject so minor SDK
    // API differences do not break compilation.
    static Type HeadChopType(){
        var t=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("VRC.SDK3.Avatars.Components.VRCHeadChop",false)).FirstOrDefault(x=>x!=null);
        if(t!=null)return t;
        return AppDomain.CurrentDomain.GetAssemblies().SelectMany(a=>{try{return a.GetTypes();}catch{return new Type[0];}}).FirstOrDefault(x=>x.Name=="VRCHeadChop"&&typeof(Component).IsAssignableFrom(x));
    }
    static HashSet<Transform> HeadChopTargets(Transform root){
        var type=HeadChopType();if(type==null)return null;var c=root.GetComponent(type);if(!c)return null;
        var arr=new SerializedObject(c).FindProperty("targetBones");var set=new HashSet<Transform>();if(arr==null||!arr.isArray)return set;
        for(int k=0;k<arr.arraySize;k++){var tr=arr.GetArrayElementAtIndex(k).FindPropertyRelative("transform");if(tr!=null&&tr.objectReferenceValue is Transform x)set.Add(x);}
        return set;
    }
    static string ConfigureHeadChop(Transform root,Transform[] keep,bool undo){
        var type=HeadChopType();var existing=type==null?null:root.GetComponent(type);
        if(keep.Length==0){if(existing){if(undo)Undo.DestroyObjectImmediate(existing);else DestroyImmediate(existing,true);}return null;}
        if(type==null)return "VRC Head Chop is not available in this VRChat SDK, so the strand may be hidden in first person. Update the VRChat SDK.";
        var c=existing?existing:(undo?Undo.AddComponent(root.gameObject,type):root.gameObject.AddComponent(type));
        var so=new SerializedObject(c);var arr=so.FindProperty("targetBones");
        if(arr==null||!arr.isArray)return "VRC Head Chop fields were not recognised. Add the Strand object to it manually with scale factor 1.";
        arr.arraySize=keep.Length;string note=null;
        for(int k=0;k<keep.Length;k++){
            var e=arr.GetArrayElementAtIndex(k);
            var tr=e.FindPropertyRelative("transform");if(tr!=null)tr.objectReferenceValue=keep[k];
            var sf=e.FindPropertyRelative("scaleFactor");if(sf!=null)sf.floatValue=1;
            var ac=e.FindPropertyRelative("applyCondition");if(ac!=null&&ac.propertyType==SerializedPropertyType.Enum)ac.enumValueIndex=0;
            if(tr==null||sf==null)note="VRC Head Chop entry fields were not recognised. Check the Head Chop component: the Strand needs scale factor 1.";
        }
        var global=so.FindProperty("globalScaleFactor");if(global!=null)global.floatValue=1;
        if(undo)so.ApplyModifiedProperties();else so.ApplyModifiedPropertiesWithoutUndo();
        Dirty(c);return note;
    }

    // ------------------------------------------------------------------ gizmos
    [DrawGizmo(GizmoType.Selected|GizmoType.NonSelected|GizmoType.InSelectionHierarchy)]
    static void PlacementGizmo(VRCContactSender sender,GizmoType type){
        bool mouth=HasTag(sender,MouthTag),finger=HasTag(sender,FingerTag);if(!mouth&&!finger)return;
        var root=mouth?sender.transform.parent:sender.transform;if(!root)return;
        bool selected=Selection.transforms.Any(t=>t==root||t.IsChildOf(root));
        var pos=sender.transform.TransformPoint(sender.position);var c=mouth?new Color(.15f,.85f,1,1):new Color(1,.65f,.12f,1);var previous=Gizmos.color;
        Gizmos.color=c;float marker=.009f;Gizmos.DrawWireSphere(pos,marker);Gizmos.DrawLine(pos-root.right*.016f,pos+root.right*.016f);Gizmos.DrawLine(pos-root.up*.016f,pos+root.up*.016f);Gizmos.DrawLine(pos-root.forward*.016f,pos+root.forward*.016f);
        if(selected){var hc=Handles.color;Handles.color=c;Handles.Label(pos+root.up*.023f,mouth?"Mouth • lip center":"Activator • fingertip");Handles.color=hc;
            if(mouth){var i=Inspect(root);if(i!=null){float worldReach=i.mouth.radius*UniformScale(i.mouth.transform);float worldNear=i.touchMouth?i.touchMouth.radius*UniformScale(i.touchMouth.transform):.058f;Gizmos.color=new Color(.15f,.85f,1,.7f);Gizmos.DrawWireSphere(pos,Mathf.Max(.005f,worldNear));
                if(i.touchFinger){Gizmos.color=new Color(1,.65f,.12f,.6f);Gizmos.DrawWireSphere(pos,i.touchFinger.radius*UniformScale(i.touchFinger.transform));}
                Handles.Label(pos-root.up*.02f,"mouth zone (blue), finger zone (orange)");Gizmos.color=new Color(.15f,.85f,1,.18f);Gizmos.DrawWireSphere(pos,worldReach);
                if(i.breath){Gizmos.color=new Color(.9f,.9f,1,.5f);Gizmos.DrawWireSphere(i.breath.transform.position,.006f);}}}
            else {Gizmos.color=new Color(1,.65f,.12f,.8f);Gizmos.DrawWireSphere(pos,sender.radius*UniformScale(sender.transform));}}
        Gizmos.color=previous;
    }

    // ------------------------------------------------------------------ VRCFury
    static Type FuryApi(){
        var t=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("com.vrcfury.api.FuryComponents",false)).FirstOrDefault(x=>x!=null);
        if(t==null)throw new Exception("VRCFury public API not found. Install or update VRCFury using VCC.");
        return t;
    }
    static object ApiCall(object obj,string method,Type[] types,params object[] args){
        var type=obj as Type ?? obj.GetType();var m=type.GetMethod(method,types);
        if(m==null)throw new Exception("VRCFury API method unavailable: "+method+". Update VRCFury.");
        try{return m.Invoke(obj is Type?null:obj,args);}catch(System.Reflection.TargetInvocationException e){throw e.InnerException??e;}
    }
    static object CreateFury(GameObject g,string method){
        var before=g.GetComponents<Component>();
        var result=ApiCall(FuryApi(),method,new[]{typeof(GameObject)},g);
        if(!EditorSceneManager.IsPreviewScene(g.scene))foreach(var c in g.GetComponents<Component>().Where(c=>c&&!before.Contains(c)))Undo.RegisterCreatedObjectUndo(c,"Add VRCFury feature");
        return result;
    }
    static SerializedProperty Feature(Component c,string kind){
        if(!c||c.GetType().FullName!="VF.Model.VRCFury")return null;
        var p=new SerializedObject(c).FindProperty("content");
        return p!=null && p.propertyType==SerializedPropertyType.ManagedReference && p.managedReferenceFullTypename.EndsWith("VF.Model.Feature."+kind,StringComparison.Ordinal)?p:null;
    }
    static Component[] OwnFury(Installation i){
        var own=OwnParameters(i);if(own.Length==0)return new Component[0];
        return i.root.GetComponents<Component>().Where(c=>{
            var p=Feature(c,"FullController");if(p==null)return false;
            var a=p.FindPropertyRelative("globalParams");if(a==null||!a.isArray)return false;
            var names=Enumerable.Range(0,a.arraySize).Select(k=>a.GetArrayElementAtIndex(k).stringValue).ToArray();
            return own.All(x=>names.Contains(x)) && names.All(IsOwnParameter);
        }).ToArray();
    }
    static void InstallFullController(Transform root,MeshRenderer renderer,ParticleSystem breath,string prefix,string[] names,Values v,bool legacy){
        var c=AnimatorController.CreateAnimatorControllerAtPath(AssetPath(prefix+"_ModularFX",".controller"));
        if(!c)throw new Exception("Could not create standalone FX.");
        var sender=root.GetComponentsInChildren<VRCContactSender>(true).Single(x=>HasTag(x,MouthTag));
        var leader=root.GetComponentsInChildren<VRCContactSender>(true).FirstOrDefault(x=>HasTag(x,LeaderTag)&&x.transform.parent==root);
        var paths=new Paths{
            strand=AnimationUtility.CalculateTransformPath(renderer.transform,root),
            sender=AnimationUtility.CalculateTransformPath(sender.transform,root),
            breath=breath?AnimationUtility.CalculateTransformPath(breath.transform,root):null,
            leader=leader?AnimationUtility.CalculateTransformPath(leader.transform,root):null};
        AddTimedController(c,prefix,names,paths,v,legacy);
        if(c.layers.Length>1)c.RemoveLayer(0); // empty default layer
        Dirty(c);
        var full=CreateFury(root.gameObject,"CreateFullController");
        ApiCall(full,"AddController",new[]{typeof(RuntimeAnimatorController),typeof(VRCAvatarDescriptor.AnimLayerType)},c,VRCAvatarDescriptor.AnimLayerType.FX);
        foreach(var n in names){ApiCall(full,"AddGlobalParam",new[]{typeof(string)},prefix+"_"+n);ApiCall(full,"AddGlobalParam",new[]{typeof(string)},prefix+"_Touch"+n);}
        if(names.Contains("Plug"))ApiCall(full,"AddGlobalParam",new[]{typeof(string)},prefix+"_TouchPlugRelease");
        if(legacy){ApiCall(full,"AddGlobalParam",new[]{typeof(string)},prefix+"_TouchMouthRks");ApiCall(full,"AddGlobalParam",new[]{typeof(string)},prefix+"_TouchFingerRks");}
        if(paths.leader!=null){ApiCall(full,"AddGlobalParam",new[]{typeof(string)},prefix+"_PeerLeader");ApiCall(full,"AddGlobalParam",new[]{typeof(string)},prefix+"_ElectSpeed");}
        var switches=MenuSwitches(prefix,names);
        var param=ScriptableObject.CreateInstance<VRCExpressionParameters>();
        param.parameters=switches.Select(x=>new VRCExpressionParameters.Parameter{name=x.parameter,valueType=VRCExpressionParameters.ValueType.Bool,defaultValue=x.defaultOn?1f:0f,saved=true,networkSynced=true}).ToArray();
        AssetDatabase.CreateAsset(param,AssetPath(prefix+"_MenuParameters",".asset"));
        var submenu=ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        submenu.controls=switches.Select(x=>new VRCExpressionsMenu.Control{name=x.label,type=VRCExpressionsMenu.Control.ControlType.Toggle,parameter=new VRCExpressionsMenu.Control.Parameter{name=x.parameter},value=1}).ToList();
        AssetDatabase.CreateAsset(submenu,AssetPath(prefix+"_KissSubmenu",".asset"));
        var menu=ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        menu.controls=new List<VRCExpressionsMenu.Control>{new VRCExpressionsMenu.Control{name="Lightless Kiss",type=VRCExpressionsMenu.Control.ControlType.SubMenu,subMenu=submenu}};
        AssetDatabase.CreateAsset(menu,AssetPath(prefix+"_Menu",".asset"));
        AddFullAsset(full,param);
        AddFullAsset(full,menu);
        foreach(var f in root.GetComponents<Component>().Where(f=>Feature(f,"FullController")!=null))Dirty(f);
    }
    // The public Full Controller API has varied across VRCFury versions.
    // Match the asset type and optional menu-prefix arguments rather than guessing an overload.
    static void AddFullAsset(object full,ScriptableObject asset){
        var methods=full.GetType().GetMethods().Where(m=>m.Name.StartsWith("Add",StringComparison.Ordinal)&&!m.ContainsGenericParameters)
            .Where(m=>m.GetParameters().Count(p=>p.ParameterType==asset.GetType())==1)
            .Where(m=>m.GetParameters().All(p=>p.ParameterType==asset.GetType()||p.ParameterType==typeof(string)||p.IsOptional))
            .OrderBy(m=>m.GetParameters().Length).ToArray();
        if(methods.Length==0)throw new Exception("VRCFury Full Controller API cannot add "+asset.GetType().Name+". Update VRCFury or use a manual VRCFury Toggle.");
        var method=methods[0];var args=method.GetParameters().Select(p=>p.ParameterType==asset.GetType()?(object)asset:p.ParameterType==typeof(string)?(object)"":p.DefaultValue).ToArray();
        try{method.Invoke(full,args);}catch(System.Reflection.TargetInvocationException e){throw e.InnerException??e;}
    }

    // ------------------------------------------------------------------ installation detection
    static bool HasTag(VRCContactSender s,string tag){return s && s.collisionTags!=null && s.collisionTags.Contains(tag);}
    sealed class Installation {
        public Transform root;
        public MeshRenderer renderer;
        public MeshFilter mesh;
        public VRCContactReceiver mouth,finger,sps,plug,touchMouth,touchFinger,touchSps,touchPlug,touchPlugRelease,touchMouthRks,touchFingerRks,peerLeader;
        public VRCContactSender sender,leaderSender;
        public ParticleSystem breath;
    }
    static bool IsStrand(MeshRenderer r){return r && r.sharedMaterial && r.sharedMaterial.shader && r.sharedMaterial.shader.name==StrandShader;}
    static bool IsBreath(ParticleSystem p){var r=p?p.GetComponent<ParticleSystemRenderer>():null;return r && r.sharedMaterial && r.sharedMaterial.shader && r.sharedMaterial.shader.name==BreathShader;}
    // Recognised by components and shaders, never by GameObject names.
    static Installation Inspect(Transform root){
        if(!root) return null;
        var rs=root.GetComponentsInChildren<MeshRenderer>(true).Where(IsStrand).ToArray();
        if(rs.Length!=1) return null;
        var r=rs[0];
        // Generated structure uses one strand and sibling contact objects.
        if(r.transform.parent!=root) return null;
        var senders=root.GetComponentsInChildren<VRCContactSender>(true).Where(x=>HasTag(x,MouthTag)).ToArray();
        var receivers=root.GetComponentsInChildren<VRCContactReceiver>(true).Where(x=>TargetsRenderer(x,r)).ToArray();
        var m=receivers.Where(x=>ShaderProp(x)=="LK_Mouth").ToArray();
        var f=receivers.Where(x=>ShaderProp(x)=="LK_Finger").ToArray();
        var sp=receivers.Where(x=>ShaderProp(x)=="LK_Sps").ToArray();
        var pl=receivers.Where(x=>ShaderProp(x)=="LK_Plug").ToArray();
        if(senders.Length!=1||m.Length!=1||f.Length!=1||sp.Length>1||pl.Length>1||!r.GetComponent<MeshFilter>())return null;
        var touches=root.GetComponentsInChildren<VRCContactReceiver>(true).Where(x=>!WritesMaterials(x)).ToArray();
        Func<string,VRCContactReceiver> getTouch=n=>touches.FirstOrDefault(x=>x.transform.parent==root && (x.gameObject.name=="Touch "+n || (!string.IsNullOrEmpty(x.parameter)&&x.parameter.EndsWith("_Touch"+n,StringComparison.Ordinal))));
        var breath=root.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p=>p.transform.parent==root&&IsBreath(p));
        var leaderSender=root.GetComponentsInChildren<VRCContactSender>(true).FirstOrDefault(x=>x.transform.parent==root&&HasTag(x,LeaderTag));
        var peerLeader=touches.FirstOrDefault(x=>x.transform.parent==root&&x.collisionTags!=null&&x.collisionTags.Contains(LeaderTag));
        return new Installation{touchPlugRelease=getTouch("PlugRelease"),touchMouthRks=getTouch("MouthRks"),touchFingerRks=getTouch("FingerRks"),leaderSender=leaderSender,peerLeader=peerLeader,root=root,renderer=r,mesh=r.GetComponent<MeshFilter>(),sender=senders[0],mouth=m[0],finger=f[0],sps=sp.FirstOrDefault(),plug=pl.FirstOrDefault(),touchPlug=getTouch("Plug"),touchMouth=getTouch("Mouth"),touchFinger=getTouch("Finger"),touchSps=getTouch("Sps"),breath=breath};
    }
    static string[] OwnParameters(Installation i){return new[]{i.mouth,i.finger,i.sps,i.plug,i.touchMouth,i.touchFinger,i.touchSps,i.touchPlug,i.touchPlugRelease,i.touchMouthRks,i.touchFingerRks,i.peerLeader}.Where(x=>x&&!string.IsNullOrEmpty(x.parameter)).Select(x=>x.parameter).Distinct().ToArray();}
    static bool IsOwnParameter(string p){return !string.IsNullOrEmpty(p)&&System.Text.RegularExpressions.Regex.IsMatch(p,@"^LK_[0-9a-f]{10}_(Mouth|Finger|Sps|Plug|TouchMouth|TouchFinger|TouchSps|TouchPlug|TouchPlugRelease|TouchMouthRks|TouchFingerRks|PeerLeader|ElectSpeed)$");}

    // ------------------------------------------------------------------ menu and input modes
    sealed class MenuSwitch {
        public string parameter,label;
        public bool defaultOn;
        public MenuSwitch(string p,string l,bool d){parameter=p;label=l;defaultOn=d;}
    }
    static MenuSwitch[] MenuSwitches(string prefix,string[] names){
        var list=new List<MenuSwitch>{new MenuSwitch(prefix+"_Enabled","Kiss Enabled",true)};
        if(names.Contains("Sps")||names.Contains("Plug"))list.Add(new MenuSwitch(prefix+"_SpsEnabled","SPS Activation",false));
        if(names.Contains("Sps"))list.Add(new MenuSwitch(prefix+"_SocketsEnabled","SPS Sockets",true));
        if(names.Contains("Plug"))list.Add(new MenuSwitch(prefix+"_PlugsEnabled","SPS Plugs",true));
        return list.ToArray();
    }
    sealed class InputMode {
        public string label;
        public string[] names;
        public Dictionary<string,bool> conditions;
    }
    static InputMode[] InputModes(string prefix,string[] names){
        var normal=names.Where(n=>n!="Sps"&&n!="Plug").ToArray();
        bool hasSocket=names.Contains("Sps"),hasPlug=names.Contains("Plug");
        string sps=prefix+"_SpsEnabled";
        var offConditions=new Dictionary<string,bool>();
        if(hasSocket||hasPlug)offConditions.Add(sps,false);
        var modes=new List<InputMode>{new InputMode{label="Normal",names=normal,conditions=offConditions}};
        if(!hasSocket&&!hasPlug)return modes.ToArray();
        for(int i=0;i<(hasSocket?2:1);i++)for(int j=0;j<(hasPlug?2:1);j++){
            var cond=new Dictionary<string,bool>{{sps,true}};
            var inputs=normal.ToList();
            if(hasSocket){cond.Add(prefix+"_SocketsEnabled",i==1);if(i==1)inputs.Add("Sps");}
            if(hasPlug){cond.Add(prefix+"_PlugsEnabled",j==1);if(j==1)inputs.Add("Plug");}
            modes.Add(new InputMode{label="SPS "+(i==1?"Sockets ":"")+(j==1?"Plugs":"")+(i==0&&j==0?"No inputs":""),names=inputs.ToArray(),conditions=cond});
        }
        return modes.ToArray();
    }
    static void BoolCondition(AnimatorStateTransition t,string p,bool value){t.AddCondition(value?AnimatorConditionMode.If:AnimatorConditionMode.IfNot,0,p);}
    static void ModeConditions(AnimatorStateTransition t,InputMode mode){foreach(var kv in mode.conditions)BoolCondition(t,kv.Key,kv.Value);}
    // Touch inputs per channel. With legacy RKS tags, a second, compensated receiver also counts.
    static string[] Touches(string prefix,string n,bool legacy){
        if(legacy&&(n=="Mouth"||n=="Finger"))return new[]{prefix+"_Touch"+n,prefix+"_Touch"+n+"Rks"};
        return new[]{prefix+"_Touch"+n};
    }
    static void AllTouchesOff(AnimatorStateTransition t,string prefix,string n,bool legacy){foreach(var p in Touches(prefix,n,legacy))BoolCondition(t,p,false);}
    // One transition per touch receiver (animator conditions cannot OR).
    static void AnyTouchOn(AnimatorState from,AnimatorState to,string prefix,string n,bool legacy,bool timed,float duration,Action<AnimatorStateTransition> extra){
        foreach(var p in Touches(prefix,n,legacy)){var t=Transition(from,to,timed);t.duration=duration;BoolCondition(t,p,true);if(extra!=null)extra(t);}
    }
    static void AddReleaseConditions(AnimatorStateTransition t,InputMode mode,string prefix,bool ignorePlugTouch,bool legacy){
        BoolCondition(t,prefix+"_Enabled",true);ModeConditions(t,mode);
        foreach(var n in mode.names){
            if(n=="Plug"&&ignorePlugTouch)t.AddCondition(AnimatorConditionMode.Less,.002f,prefix+"_Plug");
            else AllTouchesOff(t,prefix,n,legacy);
        }
    }

    // ------------------------------------------------------------------ interaction state machine
    // Per input n:  Ready -> Arming n (touch, then hold for the arming time; wobble inside the
    // release distance does not abort) -> Held n (contact held, no countdown, loops) ->
    // Extend n (starts when the target leaves the release distance: droop, thinning, break and
    // fade to zero over the full lifetime) -> Cooldown -> Wait for release.
    // Re-contact during Extend returns to Held (resetting the lifetime). Release distance is
    // 1.4x the zone (hysteresis). Master off interrupts from every state. Menu-disabled inputs
    // neither activate nor block.
    // Mouth-to-mouth adds a leader election like the original: each side claims leadership at
    // a random moment during arming by enabling a Leader sender; a side that sees the peer's
    // leader first becomes a follower (keeps timing and breath, draws no strand). Simultaneous
    // claims back off and re-roll. Runs per client; every client ends with exactly one strand.
    sealed class Paths {public string strand,sender,breath,leader;}
    enum Phase {Off,Idle,Held,Extend}
    static void AddTimedController(AnimatorController c,string prefix,string[] names,Paths paths,Values v,bool legacy){
        string enable=prefix+"_Enabled",spsEnable=prefix+"_SpsEnabled";
        string peer=prefix+"_PeerLeader",speed=prefix+"_ElectSpeed";
        bool elect=paths.leader!=null&&names.Contains("Mouth");
        foreach(var sw in MenuSwitches(prefix,names))c.AddParameter(new AnimatorControllerParameter{name=sw.parameter,type=AnimatorControllerParameterType.Bool,defaultBool=sw.defaultOn});
        foreach(var n in names){
            c.AddParameter(prefix+"_"+n,AnimatorControllerParameterType.Float);
            foreach(var p in Touches(prefix,n,legacy))c.AddParameter(p,AnimatorControllerParameterType.Bool);
        }
        string plugRelease=prefix+"_TouchPlugRelease";
        if(names.Contains("Plug"))c.AddParameter(plugRelease,AnimatorControllerParameterType.Bool);
        if(elect){c.AddParameter(peer,AnimatorControllerParameterType.Bool);c.AddParameter(new AnimatorControllerParameter{name=speed,type=AnimatorControllerParameterType.Float,defaultFloat=1});}
        var sm=new AnimatorStateMachine{name=prefix+"_Timed"};AssetDatabase.AddObjectToAsset(sm,c);
        c.AddLayer(new AnimatorControllerLayer{name="Lightless Kiss",defaultWeight=1,stateMachine=sm});
        var idle=Clip(prefix,"Idle",paths,null,Phase.Idle,v,1f/60,false);
        var off=AddState(sm,"Disabled",Clip(prefix,"Disabled",paths,null,Phase.Off,v,1f/60,false));
        var wait=AddState(sm,"Wait for release",idle);
        var cool=AddState(sm,"Cooldown",Clip(prefix,"Cooldown",paths,null,Phase.Idle,v,v.cooldown,false));
        // Default-enabled normal mode still waits for release; never arms on initialization.
        sm.defaultState=off;
        BoolCondition(Transition(off,wait,false),enable,true);
        foreach(var st in new[]{wait,cool})BoolCondition(Transition(st,off,false),enable,false);
        Transition(cool,wait,true);
        var arming=new Dictionary<string,AnimatorState>();
        var heldStates=new Dictionary<string,AnimatorState>();var extStates=new Dictionary<string,AnimatorState>();
        foreach(var n in names){
            string prox=prefix+"_"+n;bool plug=n=="Plug";bool mouth=n=="Mouth"&&elect;
            float zone=n=="Mouth"?v.mouthNear:n=="Finger"?v.fingerNear:v.spsNear;
            // Proximity is 1 at the mouth and 0 at the reach edge.
            float release=1-Mathf.Min(.95f,1.4f*zone/Mathf.Max(.001f,v.reach));
            Action<AnimatorStateTransition> stillClose=t=>t.AddCondition(AnimatorConditionMode.Greater,release,prox);
            // Plugs: separated = outside the larger release receiver (touch 1x zone, release 1.4x).
            Action<AnimatorStateTransition> separated=t=>{AllTouchesOff(t,prefix,n,legacy);if(plug)BoolCondition(t,plugRelease,false);else t.AddCondition(AnimatorConditionMode.Less,release,prox);};
            AnimatorState arm,claim=null,backoff=null;
            if(mouth){
                // Claim at a random moment inside the hold: clip (hold - 0.25 s) at speed 1..4.
                arm=AddState(sm,"Arming "+n,Clip(prefix,"Arming "+n,paths,null,Phase.Idle,v,Mathf.Max(.05f,v.armDelay-.25f),false,true));
                arm.speedParameterActive=true;arm.speedParameter=speed;
                var driver=arm.AddStateMachineBehaviour<VRCAvatarParameterDriver>();driver.localOnly=false;
                driver.parameters=new List<VRC.SDKBase.VRC_AvatarParameterDriver.Parameter>{new VRC.SDKBase.VRC_AvatarParameterDriver.Parameter{type=VRC.SDKBase.VRC_AvatarParameterDriver.ChangeType.Random,name=speed,valueMin=1,valueMax=4}};
                claim=AddState(sm,"Claim "+n,Clip(prefix,"Claim "+n,paths,null,Phase.Idle,v,.25f,true,true));
                backoff=AddState(sm,"Backoff "+n,Clip(prefix,"Backoff "+n,paths,null,Phase.Idle,v,.12f,false,true));
            } else arm=AddState(sm,"Arming "+n,Clip(prefix,"Arming "+n,paths,null,Phase.Idle,v,v.armDelay,false,true));
            arming.Add(n,arm);
            var held=AddState(sm,"Held "+n,Clip(prefix,"Held "+n,paths,n,Phase.Held,v,7f,mouth));
            var ext=AddState(sm,"Extend "+n,Clip(prefix,"Extend "+n,paths,n,Phase.Extend,v,v.duration,mouth));
            heldStates.Add(n,held);extStates.Add(n,ext);
            AnimatorState follow=null,followExt=null;
            if(mouth){
                follow=AddState(sm,"Follow "+n,Clip(prefix,"Follow "+n,paths,null,Phase.Held,v,7f,false));
                followExt=AddState(sm,"Follow Extend "+n,Clip(prefix,"Follow Extend "+n,paths,null,Phase.Extend,v,v.duration,false));
            }
            var all=new List<AnimatorState>{arm,held,ext};if(mouth)all.AddRange(new[]{claim,backoff,follow,followExt});
            foreach(var st in all)BoolCondition(Transition(st,off,false),enable,false);
            if(n=="Sps"||plug){
                string sub=prefix+(n=="Sps"?"_SocketsEnabled":"_PlugsEnabled");
                BoolCondition(Transition(arm,wait,false),spsEnable,false);BoolCondition(Transition(arm,wait,false),sub,false);
                foreach(var st in new[]{held,ext}){BoolCondition(Transition(st,cool,false),spsEnable,false);BoolCondition(Transition(st,cool,false),sub,false);}
            }
            // Arming aborts only when the target leaves the release distance (plugs: close touch).
            var armingStates=mouth?new[]{arm,claim}:new[]{arm};
            foreach(var st in armingStates){
                if(plug)BoolCondition(Transition(st,wait,false),plugRelease,false);
                else Transition(st,wait,false).AddCondition(AnimatorConditionMode.Less,release,prox);
            }
            if(mouth){
                BoolCondition(Transition(arm,follow,false),peer,true);   // peer claimed first
                stillClose(Transition(arm,claim,true));
                BoolCondition(Transition(claim,backoff,false),peer,true); // simultaneous claim
                Transition(claim,held,true);
                Transition(backoff,arm,true);                             // re-roll
            } else if(plug)BoolCondition(Transition(arm,held,true),plugRelease,true);
            else stillClose(Transition(arm,held,true));
            // Target left the tracking reach entirely: the shader has already faded it out.
            foreach(var st in new[]{held,ext})Transition(st,cool,false).AddCondition(AnimatorConditionMode.Less,.002f,prox);
            // Separation starts the full lifetime; re-contact resets it with a short blend.
            separated(Transition(held,ext,false));
            AnyTouchOn(ext,held,prefix,n,legacy,false,.25f,null);
            Transition(ext,cool,true);
            if(mouth){
                foreach(var st in new[]{follow,followExt})Transition(st,cool,false).AddCondition(AnimatorConditionMode.Less,.002f,prox);
                // Leader vanished while still in contact (e.g. it turned its menu off): take over.
                BoolCondition(Transition(follow,backoff,false),peer,false);
                separated(Transition(follow,followExt,false));
                AnyTouchOn(followExt,follow,prefix,n,legacy,false,.25f,null);
                Transition(followExt,cool,true);
            }
        }
        // A touching plug takes priority over the finger: the plug owner's guiding hand (or
        // your own) is usually inside the finger zone at the same time.
        if(names.Contains("Finger")&&names.Contains("Plug")){
            Action<AnimatorStateTransition> plugTouching=t=>{
                BoolCondition(t,enable,true);BoolCondition(t,spsEnable,true);BoolCondition(t,prefix+"_PlugsEnabled",true);
                BoolCondition(t,prefix+"_TouchPlug",true);t.AddCondition(AnimatorConditionMode.Greater,.002f,prefix+"_Plug");
            };
            plugTouching(Transition(arming["Finger"],arming["Plug"],false));
            foreach(var st in new[]{heldStates["Finger"],extStates["Finger"]}){var t=Transition(st,heldStates["Plug"],false);t.duration=.2f;plugTouching(t);}
        }
        foreach(var mode in InputModes(prefix,names)){
            var ready=AddState(sm,"Ready "+mode.label,idle);
            BoolCondition(Transition(ready,off,false),enable,false);
            // A menu change first re-arms the controller; an already-touching new input
            // must be released before it can activate. These transitions precede starts.
            foreach(var kv in mode.conditions)BoolCondition(Transition(ready,wait,false),kv.Key,!kv.Value);
            AddReleaseConditions(Transition(wait,ready,false),mode,prefix,false,legacy);
            // Retain the v0.1.7 exception for legacy-only plug close contacts.
            if(mode.names.Contains("Plug"))AddReleaseConditions(Transition(wait,ready,false),mode,prefix,true,legacy);
            foreach(var n in mode.names){
                string nn=n;
                bool fingerYields=nn=="Finger"&&mode.names.Contains("Plug");
                AnyTouchOn(ready,arming[n],prefix,n,legacy,false,.15f,t=>{BoolCondition(t,enable,true);ModeConditions(t,mode);t.AddCondition(AnimatorConditionMode.Greater,.002f,prefix+"_"+nn);if(fingerYields)BoolCondition(t,prefix+"_TouchPlug",false);});
            }
        }
        EditorUtility.SetDirty(c);
    }
    static AnimatorState AddState(AnimatorStateMachine sm,string name,AnimationClip clip){var s=sm.AddState(name);s.writeDefaultValues=false;s.speed=1;s.motion=clip;return s;}
    static AnimatorStateTransition Transition(AnimatorState from,AnimatorState to,bool timed){var t=from.AddTransition(to);t.hasExitTime=timed;t.exitTime=timed?1f:0f;t.hasFixedDuration=true;t.duration=0;t.offset=0;return t;}
    static void Curve(AnimationClip clip,string path,Type type,string prop,AnimationCurve curve){AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,type,prop),curve);}
    static AnimationCurve Const(float length,float value){return AnimationCurve.Constant(0,length,value);}
    // Every clip writes every animated property (Write Defaults off).
    static AnimationClip Clip(string prefix,string name,Paths paths,string armed,Phase phase,Values v,float length,bool leaderOn,bool contact=false){
        var clip=new AnimationClip{name=prefix+"_"+name,frameRate=60};
        float L=Mathf.Max(1f/60,length);
        foreach(var n in AllNames)Curve(clip,paths.strand,typeof(MeshRenderer),"material._Arm"+n,Const(L,n==armed?1:0));
        AnimationCurve droop,alpha,radius,brk,rate;
        if(phase==Phase.Held){
            droop=Const(L,.05f);alpha=Const(L,1);radius=Const(L,1);brk=Const(L,0);
            // No breath while kissing.
            rate=Const(L,0);
        } else if(phase==Phase.Extend){
            // Reference curves (5 s): droop eases out (fast early sag, settling late);
            // opacity eases in (holds, then falls to exactly zero). Tangents scale with lifetime.
            float k=5f/L;
            droop=new AnimationCurve(new Keyframe(0,.05f,.426f*k,.426f*k),new Keyframe(L,1,.0331f*k,.0331f*k));
            alpha=new AnimationCurve(new Keyframe(0,1,-.0313f*k,-.0313f*k),new Keyframe(L,0,-.3885f*k,-.3885f*k));
            radius=new AnimationCurve(new Keyframe(0,1,0,0),new Keyframe(L,.82f,0,0));
            brk=v.breakEnd?new AnimationCurve(new Keyframe(0,0,0,0),new Keyframe(L*.78f,0,0,0),new Keyframe(L,1,1.5f/(L*.22f),0)):Const(L,0);
            // Breath only after separating: a few puffs starting after the breath delay (clamped
            // for very short lifetimes so it always ends before the strand does).
            float b0=Mathf.Clamp(v.breathDelay,0,L*.5f),b1=b0+Mathf.Min(.1f,L*.05f),b2=Mathf.Max(b1+.01f,Mathf.Min(L-.05f,b0+1.6f));
            rate=b0>.001f?new AnimationCurve(new Keyframe(0,0,0,0),new Keyframe(b0,0,0,0),new Keyframe(b1,3.2f,0,0),new Keyframe(b2,0,0,0),new Keyframe(L,0,0,0))
                         :new AnimationCurve(new Keyframe(0,3.2f,0,0),new Keyframe(b2,0,0,0),new Keyframe(L,0,0,0));
        } else {
            droop=Const(L,0);alpha=Const(L,1);radius=Const(L,1);brk=Const(L,0);rate=Const(L,0);
        }
        Curve(clip,paths.strand,typeof(MeshRenderer),"material._Droop",droop);
        Curve(clip,paths.strand,typeof(MeshRenderer),"material._AlphaMul",alpha);
        Curve(clip,paths.strand,typeof(MeshRenderer),"material._RadiusMul",radius);
        Curve(clip,paths.strand,typeof(MeshRenderer),"material._Break",brk);
        if(paths.breath!=null){
            Curve(clip,paths.breath,typeof(ParticleSystem),"EmissionModule.rateOverTime.scalar",rate);
            // While in contact (arming or held) any puffs still in the air are hidden.
            AnimationCurve show;
            if(contact||phase==Phase.Held)show=Const(L,0);
            else if(phase==Phase.Extend){
                // Stay hidden until the separation puffs start, so puffs hidden during a quick
                // re-kiss do not pop back the instant the mouths part.
                float d0=Mathf.Clamp(v.breathDelay,0,L*.5f);
                if(d0>.001f){
                    show=new AnimationCurve(new Keyframe(0,0,0,0),new Keyframe(d0,0,0,0),new Keyframe(Mathf.Min(L,d0+.3f),BreathAlpha,0,0));
                    if(d0+.3f<L)show.AddKey(new Keyframe(L,BreathAlpha,0,0));
                } else show=Const(L,BreathAlpha);
            } else show=Const(L,BreathAlpha);
            Curve(clip,paths.breath,typeof(ParticleSystemRenderer),"material._Fade",show);
        }
        Curve(clip,paths.sender,typeof(GameObject),"m_IsActive",Const(L,phase==Phase.Off?0:1));
        if(paths.leader!=null)Curve(clip,paths.leader,typeof(GameObject),"m_IsActive",Const(L,leaderOn?1:0));
        var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=phase==Phase.Held;AnimationUtility.SetAnimationClipSettings(clip,settings);
        AssetDatabase.CreateAsset(clip,AssetPath(clip.name,".anim"));return clip;
    }

    // ------------------------------------------------------------------ strand mesh
    // Rings: rounded mouth cap, body (denser near both ends for the droplet taper), target cap.
    // uv0 = (position along strand, angle); uv1.x = cap coordinate. The shader rebuilds every
    // vertex in world space; mesh positions only matter for the renderer bounds.
    static Mesh BuildMesh(float reach,float droop){
        const int body=48,capSteps=4,sides=8;
        var rings=new List<Vector2>();
        for(int k=capSteps;k>=1;k--)rings.Add(new Vector2(0,-(float)k/capSteps));
        for(int i=0;i<=body;i++){float s=(float)i/body;rings.Add(new Vector2(.5f-.5f*Mathf.Cos(Mathf.PI*s),0));}
        for(int k=1;k<=capSteps;k++)rings.Add(new Vector2(1,(float)k/capSteps));
        var verts=new List<Vector3>();var uv=new List<Vector2>();var uv1=new List<Vector2>();var tri=new List<int>();
        for(int i=0;i<rings.Count;i++)for(int j=0;j<=sides;j++){
            float a=(float)j/sides;
            verts.Add(new Vector3(Mathf.Cos(a*2*Mathf.PI)*.001f,Mathf.Sin(a*2*Mathf.PI)*.001f,rings[i].x*reach));
            uv.Add(new Vector2(rings[i].x,a));uv1.Add(new Vector2(rings[i].y,0));
        }
        for(int i=0;i<rings.Count-1;i++)for(int j=0;j<sides;j++){int k=i*(sides+1)+j,l=k+sides+1;tri.Add(k);tri.Add(k+1);tri.Add(l);tri.Add(k+1);tri.Add(l+1);tri.Add(l);}
        var m=new Mesh{name="Lightless Kiss procedural strand "+Version};m.SetVertices(verts);m.SetUVs(0,uv);m.SetUVs(1,uv1);m.SetTriangles(tri,0);
        // Generous bounds: the strand can reach anywhere inside the reach sphere and droop below it.
        m.bounds=new Bounds(Vector3.zero,Vector3.one*(2*(reach+droop*1.8f+.05f)));
        return m;
    }
}
}
