import bpy
s=bpy.data.objects['Jake_IK_Rig'];t=bpy.data.objects['Armature_Jake']
print('TARGET_WORLD',list(t.rotation_euler),[list(x) for x in t.matrix_world])
for src,dst,f in [('Attack 1','attack_punch_01',15),('Attack 2','attack_punch_02',18),('Jumping','jump',20)]:
 for ob,n in [(s,src),(t,dst)]:
  ob.animation_data.action=bpy.data.actions[n];ob.animation_data.action_slot=ob.animation_data.action.slots[0]
 bpy.context.scene.frame_set(f);de=bpy.context.evaluated_depsgraph_get();e=s.evaluated_get(de);et=t.evaluated_get(de)
 print(src)
 for side in ['L','R']:
  print(side,'source',[list(s.matrix_world@e.pose.bones['DEF_'+b+'.'+side].head) for b in ['UpperArm','Forearm','Hand']])
  print(side,'target',[list(t.matrix_world@et.pose.bones[b+'.'+side.lower()].head) for b in ['arm1','arm2','hand']])
