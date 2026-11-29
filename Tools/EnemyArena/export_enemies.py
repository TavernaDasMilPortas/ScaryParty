"""Run with Blender 5.3: blender -b --python export_enemies.py -- --source ZIP --output MODELS.
Originals are never modified. Only exported copies receive weight repair/loop closure.
"""
import bpy, math, json, pathlib, argparse, sys, zipfile, tempfile
from mathutils import Quaternion, Vector
from mathutils.kdtree import KDTree

VARIANTS=[('WerewolfMale','walk/lobinhoanda.blend','run/lobinho_corre.blend'),('WerewolfFemale','walk/lobinha.blend','run/lobinha_corre.blend'),('VampireMale','walk/vampiro.blend','run/vampiro_corre.blend'),('VampireFemale','walk/vampira.blend','run/vampira_corre.blend'),('Ghost','walk/fantasma_semi_ok.blend','run/fantasma_corre.blend'),('ZombieMale','walk/zumbimeninoanda.blend',None),('ZombieFemale','walk/zumbimeninaanda.blend',None)]
CLIPS={'Idle':(48,True),'Walk':(33,True),'Run':(33,True),'Attack':(19,False),'Hit':(9,False),'Death':(29,False),'LungePrep':(14,False),'Lunge':(12,False),'Recover':(27,False),'BlinkOut':(12,False),'BlinkIn':(9,False),'RoofPrep':(21,False),'Land':(12,False)}

def curves(action):
 for layer in action.layers:
  for strip in layer.strips:
   for slot in action.slots:
    bag=strip.channelbag(slot)
    if bag:
     yield from bag.fcurves

def capture(rig,frame):
 bpy.context.scene.frame_set(frame)
 return {b.name:(b.location.copy(), b.rotation_quaternion.copy() if b.rotation_mode=='QUATERNION' else b.rotation_euler.to_quaternion(),b.scale.copy()) for b in rig.pose.bones}

def assign(rig,action):
 rig.animation_data_create();rig.animation_data.action=action
 if len(action.slots):rig.animation_data.action_slot=action.slots[0]

def bake(rig,name,poses,loop=False):
 act=bpy.data.actions.new(name);assign(rig,act)
 for f,pose in enumerate(poses,1):
  for bone in rig.pose.bones:
   loc,rot,scale=pose[bone.name];bone.rotation_mode='QUATERNION';bone.location=loc;bone.rotation_quaternion=rot;bone.scale=scale
   bone.keyframe_insert('location',frame=f,group=bone.name);bone.keyframe_insert('rotation_quaternion',frame=f,group=bone.name);bone.keyframe_insert('scale',frame=f,group=bone.name)
 for fc in curves(act):
  for k in fc.keyframe_points:k.interpolation='LINEAR'
 act.use_fake_user=True
 return act

def repair_weights(mesh,rig):
 names={b.name for b in rig.data.bones if b.use_deform};group_names={g.index:g.name for g in mesh.vertex_groups};valid=[];missing=[]
 for v in mesh.data.vertices:
  weights=[(group_names[g.group],g.weight) for g in v.groups if group_names.get(g.group) in names and g.weight>1e-6]
  (valid if weights else missing).append((v,weights))
 kd=KDTree(len(valid))
 for i,(v,_) in enumerate(valid):kd.insert(v.co,i)
 kd.balance()
 for v,_ in missing:
  if valid:
   _,idx,_=kd.find(v.co);weights=valid[idx][1]
  else:
   pt=rig.matrix_world.inverted()@mesh.matrix_world@v.co
   bone=min((b for b in rig.data.bones if b.use_deform),key=lambda b:(pt-(b.head_local+b.tail_local)*.5).length_squared)
   weights=[(bone.name,1)]
  total=sum(w for _,w in weights)
  for name,w in weights:
   group=mesh.vertex_groups.get(name) or mesh.vertex_groups.new(name=name);group.add([v.index],w/total,'REPLACE')
 return len(missing)

def procedural(base,name,n):
 poses=[]
 for f in range(n):
  t=f/max(1,n-1);pulse=math.sin(math.pi*t);pose={k:(v[0].copy(),v[1].copy(),v[2].copy()) for k,v in base.items()}
  def turn(b,x=0,y=0,z=0):
   if b in pose:
    l,q,s=pose[b];pose[b]=(l,q@Quaternion((1,0,0),math.radians(x))@Quaternion((0,1,0),math.radians(y))@Quaternion((0,0,1),math.radians(z)),s)
  if name=='Idle':turn('chest',x=2*math.sin(t*math.tau));turn('head',z=1.2*math.sin(t*math.tau))
  elif name=='Attack':
   a=math.sin(math.pi*min(t/.4,1)) if t<.4 else -math.sin(math.pi*(t-.4)/.6)
   turn('chest',x=12*pulse,z=10*a);turn('arm1.r',x=-65*a,z=-12*pulse);turn('arm2.r',x=-30*pulse);turn('arm1.l',x=-20*pulse)
  elif name=='Hit':turn('chest',x=-18*pulse);turn('head',x=-12*pulse)
  elif name=='Death':
   k=t*t*(3-2*t);turn('central',x=85*k);turn('head',x=15*k);turn('arm1.r',z=25*k);turn('arm1.l',z=-25*k)
  elif name=='LungePrep':turn('central',x=18*t);turn('leg1.r',x=-25*t);turn('leg2.r',x=35*t);turn('leg1.l',x=-25*t);turn('leg2.l',x=35*t);turn('arm1.r',x=35*t);turn('arm1.l',x=35*t)
  elif name=='Lunge':turn('central',x=20);turn('arm1.r',x=-65);turn('arm1.l',x=-65);turn('leg1.r',x=20);turn('leg1.l',x=20)
  elif name=='Recover':turn('chest',x=25*(1-t));turn('head',x=-10*(1-t));turn('arm1.r',x=-25*(1-t));turn('arm1.l',x=-25*(1-t))
  elif name in ('BlinkOut','BlinkIn'):
   k=t if name=='BlinkOut' else 1-t;turn('chest',y=25*k);turn('arm1.r',z=40*k);turn('arm1.l',z=-40*k)
  elif name=='RoofPrep':turn('chest',x=18*t);turn('arm1.r',z=35*t);turn('arm1.l',z=-35*t)
  elif name=='Land':turn('chest',x=30*pulse);turn('leg1.r',x=-20*pulse);turn('leg2.r',x=30*pulse);turn('leg1.l',x=-20*pulse);turn('leg2.l',x=30*pulse)
  poses.append(pose)
 return poses

def build(source,output):
 output=pathlib.Path(output);output.mkdir(parents=True,exist_ok=True);report=[]
 for variant,walk,run in VARIANTS:
  run_poses=None;run_rest=None
  if run:
   bpy.ops.wm.open_mainfile(filepath=str(source/run),load_ui=False,use_scripts=False);r=next(o for o in bpy.data.objects if o.type=='ARMATURE');run_rest={b.name:b.matrix_local.copy() for b in r.data.bones};run_poses=[capture(r,f) for f in range(1,34)]
  bpy.ops.wm.open_mainfile(filepath=str(source/walk),load_ui=False,use_scripts=False)
  rig=next(o for o in bpy.data.objects if o.type=='ARMATURE');meshes=[o for o in bpy.data.objects if o.type=='MESH' and any(m.type=='ARMATURE' and m.object==rig for m in o.modifiers)]
  walk_poses=[capture(rig,f) for f in range(1,34)]
  mismatch=run_rest is not None and any(max(abs(a-b) for ra,rb in zip(b.matrix_local,run_rest[b.name]) for a,b in zip(ra,rb))>.001 for b in rig.data.bones)
  if mismatch:raise RuntimeError('Rest pose mismatch: '+variant)
  repairs={o.name:repair_weights(o,rig) for o in meshes}
  # Remove only unrelated objects from the temporary scene; all authored source files stay untouched.
  for o in list(bpy.data.objects):
   if o not in meshes and o!=rig:bpy.data.objects.remove(o,do_unlink=True)
  rig.animation_data_clear();rig.name='Rig';rig.data.name='Rig'
  for p in rig.pose.bones:p.location=(0,0,0);p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.scale=(1,1,1)
  # Translate the entire model to the armature origin without changing its bind matrices.
  delta=-rig.location.copy()
  for o in [rig]+meshes:
   if o.parent not in [rig]+meshes:o.location+=delta
  actions=[]
  for name,poses in [('Walk',walk_poses),('Run',run_poses or walk_poses)]:
   # Smooth the final four samples back to the first pose for a continuous cycle.
   for j in range(4):
    k=len(poses)-4+j;w=(j+1)/4
    poses[k]={bn:(poses[k][bn][0].lerp(poses[0][bn][0],w),poses[k][bn][1].slerp(poses[0][bn][1],w),poses[k][bn][2].lerp(poses[0][bn][2],w)) for bn in poses[k]}
   # Keep locomotion in place; the NavMeshAgent owns world displacement.
   root='central';origin=poses[0][root][0].copy()
   for pose in poses:
    loc,q,s=pose[root];loc.x=origin.x;loc.z=origin.z;pose[root]=(loc,q,s)
   actions.append(bake(rig,name,poses,True))
  base=walk_poses[0]
  for name,(n,loop) in CLIPS.items():
   if name not in ('Walk','Run'):actions.append(bake(rig,name,procedural(base,name,n),loop))
  # Export one named NLA take per clip. Each take begins at frame 1.
  rig.animation_data.action=None
  for a in actions:
   track=rig.animation_data.nla_tracks.new();track.name=a.name;strip=track.strips.new(a.name,1,a);strip.action_frame_start=1;strip.action_frame_end=CLIPS[a.name][0]
  bpy.ops.object.select_all(action='DESELECT')
  for o in [rig]+meshes:o.select_set(True)
  bpy.context.view_layer.objects.active=rig
  bpy.context.scene.render.fps=24;bpy.context.scene.frame_start=1;bpy.context.scene.frame_end=48
  fbx=output/(variant+'.fbx')
  bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0,path_mode='COPY',embed_textures=True)
  report.append({'variant':variant,'sourceWalk':walk,'sourceRun':run,'bones':len(rig.data.bones),'meshes':len(meshes),'vertices':sum(len(o.data.vertices) for o in meshes),'repairedUnweightedVertices':repairs,'clips':list(CLIPS),'runFallback':run is None,'restPoseMatchesRun':not mismatch})
  # Save an editable working copy separately from Unity imports.
  for tr in rig.animation_data.nla_tracks:tr.mute=True
  assign(rig,actions[0]);bpy.context.scene.frame_set(1)
 (output/'export_report.json').write_text(json.dumps(report,indent=2),encoding='utf8')

if __name__=='__main__':
 args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else sys.argv[1:];ap=argparse.ArgumentParser();ap.add_argument('--source',required=True);ap.add_argument('--output',required=True);a=ap.parse_args(args)
 with tempfile.TemporaryDirectory() as td:
  with zipfile.ZipFile(a.source) as z:z.extractall(td)
  build(pathlib.Path(td)/'anima inimigos',a.output)
