import bpy,json
rig=bpy.data.objects['Finn_IK_Rig'];report=[]
for name,speed in [('walk',1.2),('run',2.88),('crouch_walk',.45)]:
 a=bpy.data.actions['FINN20_'+name];rig.animation_data.action=a;rig.animation_data.action_slot=a.slots[0]
 start,end=map(int,a.frame_range);worst=0;steps=[];contact=[]
 for side in ['L','R']:
  prev=None
  for f in range(start,end+1):
   bpy.context.scene.frame_set(f);e=rig.evaluated_get(bpy.context.evaluated_depsgraph_get());u=(f-start)/(end-start);q=(u+(0 if side=='L' else .5))%1
   foot=e.pose.bones['DEF_Foot.'+side].head;goal=e.pose.bones['CTRL_Foot_IK.'+side].head
   worst=max(worst,(foot-goal).length)
   if q<.5:
    contact.append(abs(foot.z-.075))
    if prev and prev[0]<q:steps.append((foot.y-prev[1])*24)
    prev=(q,foot.y)
   else:prev=None
 mean=sum(steps)/len(steps)
 report.append({'clip':name,'controller_speed':speed,'mean_planted_foot_backward_speed':mean,'forward_step_correct':mean>0,'max_IK_reach_error_m':worst,'max_ground_contact_height_error_m':max(contact),'speed_difference_m_s':abs(mean-speed)})
open('C:/Users/Enes/Desktop/final hw/Tools/finn20_gaits.json','w').write(json.dumps(report,indent=2))
print(json.dumps(report))
