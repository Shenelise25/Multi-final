import bpy,json,os
from mathutils import Matrix
BASE=r'C:/Users/Enes/Desktop/final hw'
s=bpy.data.objects['Jake_IK_Rig']; originals=[a for a in bpy.data.actions if a.name.startswith('V3_')]
authored_fps=bpy.context.scene.render.fps; authored_fps_base=bpy.context.scene.render.fps_base
# Newly authored gait cycles already use forward stepping.
bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode!='OBJECT' else None
# Remove older export skeletons so the FBX skeleton keeps its exact Unity name.
for obj in [o for o in bpy.data.objects if o.type=='ARMATURE' and o!=s]:
 if obj.name in bpy.data.objects:
  for child in list(obj.children_recursive): bpy.data.objects.remove(child,do_unlink=True)
  bpy.data.objects.remove(obj,do_unlink=True)
before=set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=BASE+'/Assets/Art/Character/Jake/Models/SKM_Jake_v2.fbx')
t=next(o for o in bpy.data.objects if o not in before and o.type=='ARMATURE')
# Imported template animation must not contaminate evaluated retarget poses.
t.animation_data_clear()
for p in t.pose.bones:
 for c in list(p.constraints): p.constraints.remove(c)
mapping={'root':'CTRL_Root','spine1':'DEF_Pelvis','spine2':'DEF_Spine','spine3':'DEF_Chest','spine4':'DEF_Head','face':'DEF_Head'}
for side in ['l','r']:
 for dst,src in [('shoulder','Clavicle'),('arm1','UpperArm'),('arm2','Forearm'),('hand','Hand'),('hip','Hip'),('leg1','Thigh'),('leg2','Shin'),('foot','Foot')]: mapping[dst+'.'+side]='DEF_'+src+'.'+side.upper()
# Source is metre-sized. Target FBX uses its original object scale; rest axes remain untouched.
scale=1.0/abs(t.scale.x)
S=Matrix.Diagonal((scale,scale,scale,1)); Si=S.inverted()
order=sorted(t.pose.bones,key=lambda p:len(p.parent_recursive))
report={'mapping':mapping,'gait_fix':'Original V2 gait cycles: planted feet move +Y, opposite to -Y forward.','exports':[]}
os.makedirs(BASE+'/Assets/Animations/Final20',exist_ok=True)
# FBX import changes Blender scene FPS to the template take rate. Restore authored timing.
bpy.context.scene.render.fps=authored_fps
bpy.context.scene.render.fps_base=authored_fps_base
names={a.name:a.name[3:] for a in originals}
for a in originals:
 s.animation_data.action=a
 if a.slots: s.animation_data.action_slot=a.slots[0]
 start,end=map(int,a.frame_range)
 baked=bpy.data.actions.new('FINAL_'+names[a.name]); baked.use_fake_user=True
 t.animation_data_create(); t.animation_data.action=baked
 for f in range(start,end+1):
  bpy.context.scene.frame_set(f)
  e=s.evaluated_get(bpy.context.evaluated_depsgraph_get())
  deltas={}
  for p in order:
   src=mapping.get(p.name)
   if src:
    d=S @ e.pose.bones[src].matrix @ s.data.bones[src].matrix_local.inverted() @ Si
   else: d=deltas[p.parent.name] if p.parent else Matrix.Identity(4)
   deltas[p.name]=d
   p.matrix=d @ p.bone.matrix_local
   # Retarget orientation, but keep the template arm joints anchored to their parents.
   # Applying each source world-space delta to a differently proportioned rest skeleton
   # introduces nonzero local translations and visibly disconnects elbows and wrists.
   if p.name.split('.')[0] in {'shoulder','arm1','arm2','hand','fingers','thumb','hip','leg1','leg2'}:
    p.location=(0,0,0)
   bpy.context.view_layer.update()
   p.rotation_mode='QUATERNION'
   for path in ['location','rotation_quaternion','scale']: p.keyframe_insert(data_path=path,frame=f,group=p.name)
  for side in ['l','r']:
   foot=t.pose.bones['foot.'+side]
   shin=t.pose.bones['leg2.'+side]
   offset=foot.bone.head_local-shin.bone.tail_local
   shin_delta=shin.matrix @ shin.bone.matrix_local.inverted()
   pose=foot.matrix.copy()
   pose.translation=shin.tail + shin_delta.to_3x3() @ offset
   foot.matrix=pose
   bpy.context.view_layer.update()
   for path in ['location','rotation_quaternion','scale']:
    foot.keyframe_insert(data_path=path,frame=f,group=foot.name)

 bpy.context.scene.frame_start=start; bpy.context.scene.frame_end=end
 bpy.ops.object.select_all(action='DESELECT'); t.select_set(True); bpy.context.view_layer.objects.active=t
 for obj in bpy.data.objects:
  if obj not in before and obj.type=='MESH': obj.select_set(True)
 out=BASE+'/Assets/Animations/Final20/'+names[a.name]+'.fbx'
 bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'ARMATURE','MESH'},global_scale=1.0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,use_armature_deform_only=False,bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,bake_anim_step=1,bake_anim_simplify_factor=0)
 report['exports'].append({'source':a.name,'clip':names[a.name],'frames':[start,end],'bones':len(t.pose.bones)})
# Keep both corrected source and baked target in a reviewable workspace file.
for obj in bpy.data.objects:
 if obj not in before: obj.hide_set(True); obj.hide_render=True
bpy.ops.object.select_all(action='DESELECT')
s.hide_set(False); s.select_set(True); bpy.context.view_layer.objects.active=s
s.animation_data.action=bpy.data.actions['V3_idle']; s.animation_data.action_slot=s.animation_data.action.slots[0]
bpy.context.scene.frame_start=1; bpy.context.scene.frame_end=73; bpy.context.scene.frame_set(1)
for a in originals: a.use_fake_user=True
for a in list(bpy.data.actions):
 if not a.name.startswith(('V3_','FINAL_')): bpy.data.actions.remove(a)
# Open the source motion library with the animated rig selected.
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type=='DOPESHEET_EDITOR':
   area.spaces.active.mode='ACTION'
   area.spaces.active.dopesheet.show_only_selected=False
bpy.ops.wm.save_as_mainfile(filepath=BASE+'/Jake_Final20.blend')
open(BASE+'/Tools/final20_retarget_report.json','w').write(json.dumps(report,indent=2))
