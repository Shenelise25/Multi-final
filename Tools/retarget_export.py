import bpy,json,os
from mathutils import Matrix
BASE=r'C:/Users/Enes/Desktop/final hw'
s=bpy.data.objects['Jake_IK_Rig']; originals=list(bpy.data.actions)
authored_fps=bpy.context.scene.render.fps; authored_fps_base=bpy.context.scene.render.fps_base
# Reverse the three authored backwards gait cycles, including Bezier handles.
for a in originals:
 if a.name not in ['Walking','Running','Crouch Walk']: continue
 start,end=a.frame_range
 for layer in a.layers:
  for strip in layer.strips:
   for bag in strip.channelbags:
    for fc in bag.fcurves:
     for k in fc.keyframe_points:
      l=k.handle_left.copy(); r=k.handle_right.copy()
      k.co.x=start+end-k.co.x
      k.handle_left=(start+end-r.x,r.y); k.handle_right=(start+end-l.x,l.y)
     fc.update()
bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode!='OBJECT' else None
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
report={'mapping':mapping,'gait_fix':'Reversed Walking, Running and Crouch Walk keys and Bezier handles; planted feet now move toward +Y (backwards relative to -Y facing).','exports':[]}
os.makedirs(BASE+'/Assets/Animations/Custom',exist_ok=True)
# FBX import changes Blender scene FPS to the template take rate. Restore authored timing.
bpy.context.scene.render.fps=authored_fps
bpy.context.scene.render.fps_base=authored_fps_base
names={'Walking':'walk','Running':'run','Crouch Walk':'crouch_walk','Dash':'dash','Jumping':'jump','Attack 1':'attack_punch_01','Attack 2':'attack_punch_02','Death':'death'}
for a in originals:
 s.animation_data.action=a
 if a.slots: s.animation_data.action_slot=a.slots[0]
 start,end=map(int,a.frame_range)
 baked=bpy.data.actions.new(names[a.name]); baked.use_fake_user=True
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
   if p.name.split('.')[0] in {'shoulder','arm1','arm2','hand','fingers','thumb'}:
    p.location=(0,0,0)
   bpy.context.view_layer.update()
   p.rotation_mode='QUATERNION'
   for path in ['location','rotation_quaternion','scale']: p.keyframe_insert(data_path=path,frame=f,group=p.name)
 bpy.context.scene.frame_start=start; bpy.context.scene.frame_end=end
 bpy.ops.object.select_all(action='DESELECT'); t.select_set(True); bpy.context.view_layer.objects.active=t
 for obj in bpy.data.objects:
  if obj not in before and obj.type=='MESH': obj.select_set(True)
 out=BASE+'/Assets/Animations/Custom/'+names[a.name]+'.fbx'
 bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'ARMATURE','MESH'},global_scale=1.0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,use_armature_deform_only=False,bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,bake_anim_step=1,bake_anim_simplify_factor=0)
 report['exports'].append({'source':a.name,'clip':names[a.name],'frames':[start,end],'bones':len(t.pose.bones)})
# Keep both corrected source and baked target in a reviewable workspace file.
for obj in bpy.data.objects:
 if obj not in before: obj.hide_set(True); obj.hide_render=True
bpy.ops.object.select_all(action='DESELECT')
s.hide_set(False); s.select_set(True); bpy.context.view_layer.objects.active=s
s.animation_data.action=bpy.data.actions['Walking']; s.animation_data.action_slot=s.animation_data.action.slots[0]
bpy.context.scene.frame_start=1; bpy.context.scene.frame_end=32; bpy.context.scene.frame_set(1)
for a in originals: a.use_fake_user=True
bpy.ops.wm.save_as_mainfile(filepath=BASE+'/Backups/Jake_Corrected_Retargeted.blend')
open(BASE+'/Tools/retarget_report.json','w').write(json.dumps(report,indent=2))
