import bpy,json
r=bpy.data.objects['Finn_IK_Rig'];a=bpy.data.actions['FINN20_death'];r.animation_data.action=a;r.animation_data.action_slot=a.slots[0]
values=[]
for f in range(1,82):
 bpy.context.scene.frame_set(f);e=bpy.data.objects['Finn_Mesh'].evaluated_get(bpy.context.evaluated_depsgraph_get());values.append(min((e.matrix_world@v.co).z for v in e.data.vertices))
report={'animation':'death','frames':len(values),'min_height_m':min(values),'max_height_m':max(values),'final_height_m':values[-1],'ground_contact_pass':max(abs(v) for v in values)<.001}
open('C:/Users/Enes/Desktop/final hw/Tools/finn20_death_ground.json','w').write(json.dumps(report,indent=2));print(report)
