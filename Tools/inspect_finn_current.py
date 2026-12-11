import bpy,json
out={'file':bpy.data.filepath,'fps':bpy.context.scene.render.fps,'objects':[],'actions':[]}
for o in bpy.data.objects:
 if o.type in {'ARMATURE','MESH'}:
  d={'name':o.name,'type':o.type,'parent':o.parent.name if o.parent else None,'location':list(o.location),'rotation':list(o.rotation_euler),'scale':list(o.scale),'hidden':o.hide_get()}
  if o.type=='ARMATURE':
   d['bones']=[{'name':b.name,'parent':b.parent.name if b.parent else None,'head':list(b.head_local),'tail':list(b.tail_local),'deform':b.use_deform} for b in o.data.bones]
   d['constraints']=[{'bone':p.name,'type':c.type,'target':c.target.name if getattr(c,'target',None) else None,'subtarget':getattr(c,'subtarget',None),'chain':getattr(c,'chain_count',None)} for p in o.pose.bones for c in p.constraints]
  else:d['mods']=[{'type':m.type,'object':m.object.name if getattr(m,'object',None) else None} for m in o.modifiers]; d['bounds']=[list(v) for v in o.bound_box]
  out['objects'].append(d)
for a in bpy.data.actions:out['actions'].append({'name':a.name,'frames':list(a.frame_range),'slots':[s.identifier for s in a.slots]})
open('C:/Users/Enes/Desktop/final hw/Tools/finn_current_inventory.json','w').write(json.dumps(out,indent=2))
