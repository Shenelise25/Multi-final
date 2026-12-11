import bpy,json
s=bpy.data.objects['Jake_IK_Rig']; t=bpy.data.objects['Armature_Jake']; out={}
for n in ['DEF_UpperArm.L','DEF_Forearm.L','DEF_Hand.L','CTRL_Hand_IK.L','CTRL_Elbow_Pole.L']:
 p=s.pose.bones[n]
 out[n]={'constraints':[{'name':c.name,'type':c.type,**{k:getattr(c,k) for k in ['chain_count','use_stretch','pole_angle','subtarget','pole_subtarget','owner_space','target_space'] if hasattr(c,k)}} for c in p.constraints]}
for source,target in [('Attack 1','attack_punch_01'),('Attack 2','attack_punch_02'),('Jumping','jump')]:
 s.animation_data.action=bpy.data.actions[source];s.animation_data.action_slot=s.animation_data.action.slots[0]
 t.animation_data.action=bpy.data.actions[target];t.animation_data.action_slot=t.animation_data.action.slots[0]
 samples=[]
 for f in range(1,int(s.animation_data.action.frame_range[1])+1):
  bpy.context.scene.frame_set(f); e=s.evaluated_get(bpy.context.evaluated_depsgraph_get());et=t.evaluated_get(bpy.context.evaluated_depsgraph_get())
  row={'frame':f}
  for side in ['L','R']:
   chain=[e.pose.bones['DEF_'+n+'.'+side] for n in ['UpperArm','Forearm','Hand']]
   row[side]={'source_lengths':[(chain[i+1].head-chain[i].head).length for i in range(2)],'target_gaps':[(et.pose.bones[a+'.'+side.lower()].tail-et.pose.bones[b+'.'+side.lower()].head).length*t.scale.x for a,b in [('shoulder','arm1'),('arm1','arm2'),('arm2','hand')]],'source_hand':list(chain[-1].head)}
  samples.append(row)
 out[source]=samples
open(r'C:/Users/Enes/Desktop/final hw/Tools/arm_diagnostics.json','w').write(json.dumps(out,indent=2))
print({n:v for n,v in out.items() if not isinstance(v,list)})
for n in ['Attack 1','Attack 2','Jumping']:
 print(n, 'max target gaps',max(max(x[side]['target_gaps']) for x in out[n] for side in ['L','R']),'source arm lengths',[(min(x['L']['source_lengths'][i] for x in out[n]),max(x['L']['source_lengths'][i] for x in out[n])) for i in range(2)])
