"""Blender 5.x: export the seven provided files as four visuals and three rig clips.
Run via Blender background mode, not standalone Python.
"""
import bpy, json, pathlib, sys, math
from mathutils import Vector

args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
if len(args) != 2:
    raise SystemExit('Uso: blender --background --python-exit-code 1 --python exportar.py -- fontes destino')
src, dst = map(lambda x: pathlib.Path(x).resolve(), args)
dst.mkdir(parents=True, exist_ok=True)
report = []


def open_source(name):
    path = src / name
    if not path.is_file():
        raise FileNotFoundError(path)
    bpy.ops.wm.open_mainfile(filepath=str(path))
    if bpy.context.object is not None and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')


def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.hide_set(False)
        obj.hide_viewport = False
        obj.hide_select = False
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.context.view_layer.update()


def export_fbx(name, animated):
    path = dst / (name + '.fbx')
    temp = dst / (name + '.tmp.fbx')
    result = bpy.ops.export_scene.fbx(
        filepath=str(temp), use_selection=True, object_types={'MESH', 'ARMATURE'} if animated else {'MESH'},
        axis_forward='-Z', axis_up='Y', global_scale=1.0, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_NONE', use_mesh_modifiers=True, add_leaf_bones=False,
        use_armature_deform_only=False, bake_anim=animated, bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
        path_mode='AUTO', embed_textures=False,
    )
    if 'FINISHED' not in result or not temp.is_file() or temp.stat().st_size < 256:
        raise RuntimeError('FBX não exportado: ' + name)
    temp.replace(path)
    return path.stat().st_size


def visual(filename, output, preferred):
    open_source(filename)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    obj = bpy.context.scene.objects.get(preferred)
    if obj is None or obj.type != 'MESH':
        raise RuntimeError(f'{filename}: objeto {preferred!r} não encontrado. Meshes: {[o.name for o in meshes]}')
    select([obj])
    # Evaluate Geometry Nodes and other modifiers; retain the original source file untouched.
    bpy.context.view_layer.update()
    evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True, depsgraph=bpy.context.evaluated_depsgraph_get())
    if len(mesh.vertices) == 0:
        raise RuntimeError(f'{filename}: mesh avaliada sem vértices; verifique Geometry Nodes/instâncias.')
    baked = bpy.data.objects.new(output, mesh)
    bpy.context.collection.objects.link(baked)
    baked.matrix_world = obj.matrix_world.copy()
    select([baked])
    # Bake rotation/scale, leave position normalized at the model's original origin.
    baked.location = Vector((0, 0, 0))
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    size = export_fbx(output, False)
    report.append({'source':filename,'output':output+'.fbx','object':obj.name,'evaluated_vertices':len(mesh.vertices),'bytes':size})


def animation(filename, output):
    open_source(filename)
    rigs = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE' and o.animation_data and o.animation_data.action]
    if len(rigs) != 1:
        raise RuntimeError(f'{filename}: esperado um rig com Action; encontrados {[o.name for o in rigs]}')
    rig = rigs[0]
    action = rig.animation_data.action
    action.name = output
    start, end = (math.floor(action.frame_range[0]), math.ceil(action.frame_range[1]))
    if end <= start:
        raise RuntimeError(f'{filename}: Action sem intervalo animado: {start}..{end}')
    scene = bpy.context.scene
    scene.frame_start, scene.frame_end = start, end
    scene.frame_set(start)
    # Include the skinned character to ensure Generic rig import; omit the attached prop.
    skins = [o for o in scene.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' and m.object == rig for m in o.modifiers)]
    select([rig] + skins)
    size = export_fbx(output, True)
    report.append({'source':filename,'output':output+'.fbx','action':action.name,'frames':[start,end], 'fps':scene.render.fps/scene.render.fps_base,'bones':[b.name for b in rig.data.bones],'bytes':size})


visual('armory.blend','Armory','Cube')
visual('pistola.blend','Pistol','Cube')
visual('espingarda.blend','Shotgun','Cube')
visual('porrete.blend','Club','porrete')
animation('personagem_pistola.blend','Pistol_Fire')
animation('personagem_espingarda.blend','Shotgun_Fire')
animation('personagem_porrete.blend','Club_Attack')
(dst / 'Armory_Export_Report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('ARMORY EXPORT OK:', len(report), 'FBX', dst)
