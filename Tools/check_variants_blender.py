import bpy,json,math
s=bpy.data.objects['Jake_IK_Rig'];t=bpy.data.objects['Armature_Jake'];results={}
for a in [a for a in bpy.data.actions if a.name.startswith('V2_')]:
 name=a.name[3:];b=bpy.data.actions['EXPORT_'+name]
 s.animation_data.action=a;s.animation_data.action_slot=a.slots[0]
 t.animation_data.action=b;t.animation_data.action_slot=b.slots[0]
 maxgap=0;maxstep=0;prev={}; stance=[]
 for f in range(int(a.frame_range[0]),int(a.frame_range[1])+1):
  bpy.context.scene.frame_set(f);et=t.evaluated_get(bpy.context.evaluated_depsgraph_get())
  for side in ['l','r']:
   for parent,child in [('shoulder','arm1'),('arm1','arm2'),('arm2','hand'),('hip','leg1'),('leg1','leg2')]:
    gap=(et.pose.bones[parent+'.'+side].tail-et.pose.bones[child+'.'+side].head).length*t.scale.x
    maxgap=max(maxgap,gap)
   for n in ['arm1','arm2','hand']:
    p=et.pose.bones[n+'.'+side];q=p.matrix.to_quaternion();key=p.name
    if key in prev:
     angle=math.degrees(q.rotation_difference(prev[key]).angle)
     maxstep=max(maxstep,min(angle,360-angle))
    prev[key]=q.copy()
  if name in ['walk','run','crouch_walk']:
   es=s.evaluated_get(bpy.context.evaluated_depsgraph_get())
   stance.append({side:es.pose.bones['DEF_Foot.'+side].head.copy() for side in ['L','R']})
 result={'max_arm_joint_gap_m':maxgap,'max_rotation_step_degrees':maxstep,'frames':int(a.frame_range[1])}
 assert maxgap<0.00001,(name,maxgap)
 assert maxstep<65,(name,'rotation snap',maxstep)
 if stance:
  ds=[]
  for side in ['L','R']:
   floor=min(x[side].z for x in stance)
   ds.extend(v[side].y-u[side].y for u,v in zip(stance,stance[1:]) if max(u[side].z,v[side].z)<floor+0.008)
  result['mean_planted_foot_backward_y']=sum(ds)/len(ds)
  assert result['mean_planted_foot_backward_y']>0,name
 results[name]=result
open(r'C:/Users/Enes/Desktop/final hw/Tools/blender_variants_checks.json','w').write(json.dumps(results,indent=2))
print('PASS',len(results),'variants; connected arms and forward gaits')
print('MAX_ROTATION_STEP',max((v['max_rotation_step_degrees'],k) for k,v in results.items()))
