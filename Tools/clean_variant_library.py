import bpy
originals={'Attack 1','Attack 2','Crouch Walk','Dash','Death','Jumping','Running','Walking'}
removed=[]
for a in list(bpy.data.actions):
 if not a.name.startswith(('V2_','EXPORT_')) and a.name not in originals:
  removed.append(a.name);bpy.data.actions.remove(a,do_unlink=True)
for a in bpy.data.actions:a.use_fake_user=True
bpy.ops.wm.save_as_mainfile(filepath=r'C:/Users/Enes/Desktop/final hw/Backups/Jake_All_Custom_Variants.blend')
print('ACTION_LIBRARY',len(bpy.data.actions),'teacher import takes removed',len(removed))
