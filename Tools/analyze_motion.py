import bpy,json
from mathutils import Vector
s=bpy.data.objects['Jake_IK_Rig']; out={}
for a in bpy.data.actions:
 s.animation_data.action=a
 out[a.name]={'curves':[], 'samples':[]}
 for layer in a.layers:
  for strip in layer.strips:
   for bag in strip.channelbags:
    out[a.name]['curves'] += [{'path':f.data_path,'i':f.array_index,'keys':[(p.co.x,p.co.y) for p in f.keyframe_points]} for f in bag.fcurves]
 for f in range(int(a.frame_range[0]),int(a.frame_range[1])+1,3):
  bpy.context.scene.frame_set(f); e=s.evaluated_get(bpy.context.evaluated_depsgraph_get())
  out[a.name]['samples'].append({'f':f,**{n:list(e.pose.bones[n].matrix.translation) for n in ['DEF_Foot.L','DEF_Foot.R','DEF_Pelvis','CTRL_Root']}})
out['rest']={b.name:{'head':list(b.head_local),'tail':list(b.tail_local)} for b in s.data.bones}
out['meshes']=[{'name':o.name,'bounds':[list(o.matrix_world@Vector(v)) for v in o.bound_box]} for o in bpy.data.objects if o.type=='MESH']
open(r'C:/Users/Enes/Desktop/final hw/Tools/motion_analysis.json','w').write(json.dumps(out,indent=2))
