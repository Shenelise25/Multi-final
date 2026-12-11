import bpy,json
r={'actions':[], 'armatures':[], 'objects':[]}
for a in bpy.data.actions:
 r['actions'].append({'name':a.name,'range':list(a.frame_range),'slots':[s.identifier for s in a.slots]})
for o in bpy.data.objects:
 if o.type=='ARMATURE': r['armatures'].append({'name':o.name,'matrix':[list(v) for v in o.matrix_world],'bones':[{'name':b.name,'parent':b.parent.name if b.parent else None,'head':list(b.head_local),'tail':list(b.tail_local)} for b in o.data.bones]})
 r['objects'].append({'name':o.name,'type':o.type,'parent':o.parent.name if o.parent else None})
open(r'C:/Users/Enes/Desktop/final hw/Tools/blender_inventory.json','w').write(json.dumps(r,indent=2))
bpy.ops.import_scene.fbx(filepath=r'C:/Users/Enes/Desktop/final hw/Assets/Art/Character/Jake/Models/SKM_Jake_v2.fbx')
r['target']=[{'name':o.name,'scale':list(o.scale),'bones':[{'name':b.name,'parent':b.parent.name if b.parent else None,'head':list(b.head_local),'tail':list(b.tail_local)} for b in o.data.bones]} for o in bpy.context.selected_objects if o.type=='ARMATURE']
open(r'C:/Users/Enes/Desktop/final hw/Tools/blender_inventory.json','w').write(json.dumps(r,indent=2))
