import bpy,json
s=bpy.data.objects['Jake_IK_Rig']; out={}
for n in ['Walking','Running','Crouch Walk']:
 a=bpy.data.actions[n];s.animation_data.action=a;s.animation_data.action_slot=a.slots[0]
 samples=[]
 for f in range(int(a.frame_range[0]),int(a.frame_range[1])+1):
  bpy.context.scene.frame_set(f);e=s.evaluated_get(bpy.context.evaluated_depsgraph_get())
  samples.append({side:e.pose.bones['DEF_Foot.'+side].matrix.translation.copy() for side in ['L','R']})
 ds=[]
 for side in ['L','R']:
  floor=min(v[side].z for v in samples)
  ds += [v[side].y-u[side].y for u,v in zip(samples,samples[1:]) if max(u[side].z,v[side].z)<floor+0.008]
 mean=sum(ds)/len(ds)
 assert mean>0,(n,mean)
 out[n]={'planted_samples':len(ds),'mean_backwards_stance_delta_y':mean,'pass':True}
open(r'C:/Users/Enes/Desktop/final hw/Tools/gait_checks.json','w').write(json.dumps(out,indent=2))
print(out)
