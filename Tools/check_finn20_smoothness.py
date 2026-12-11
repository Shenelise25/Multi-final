import bpy,json,math
r=bpy.data.objects['Finn_IK_Rig'];out=[]
for a in bpy.data.actions:
 r.animation_data.action=a;r.animation_data.action_slot=a.slots[0];previous={};peak=(0,'',0);peaks=[]
 for f in range(int(a.frame_range[0]),int(a.frame_range[1])+1):
  bpy.context.scene.frame_set(f);e=r.evaluated_get(bpy.context.evaluated_depsgraph_get())
  for p in e.pose.bones:
   if not p.name.startswith('DEF_'):continue
   q=p.matrix_basis.to_quaternion()
   if p.name in previous:
    angle=math.degrees(previous[p.name].rotation_difference(q).angle);angle=min(angle,360-angle)
    if angle>peak[0]:peak=(angle,p.name,f)
    if angle>60:peaks.append((round(angle,2),p.name,f))
   previous[p.name]=q
 out.append({'action':a.name,'peak':peak,'snaps':peaks[:20]})
open('C:/Users/Enes/Desktop/final hw/Tools/finn20_smoothness.json','w').write(json.dumps(out,indent=2));print(json.dumps(out))
