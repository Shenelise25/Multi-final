"""Author original control-rig motion; no teacher animation curves are copied."""
import bpy, math, json, os
from mathutils import Vector, Euler, Quaternion, Matrix

BASE = r'C:/Users/Enes/Desktop/final hw'
rig = bpy.data.objects['Finn_IK_Rig']
rig.animation_data_clear()
bpy.context.scene.render.fps = 24
bpy.context.scene.render.fps_base = 1
TAU = 2 * math.pi

specs = {
 'idle': (73, True, 'Curious head turns, relaxed asymmetric hands and breathing'),
 'attack_idle': (37, True, 'Compact boxer guard with weight shifts'),
 'walk': (25, True, 'Jaunty marching gait with broad opposite arm swings'),
 'run': (17, True, 'Low forward sprint with bent elbows and high recovery feet'),
 'jump': (25, False, 'Squash, star-shaped arms, tucked knees and soft landing'),
 'dash': (19, False, 'Short windup, forward shoulder drive and braced recovery'),
 'attack_punch_01': (21, False, 'Right cross with shoulder windup and guarded recovery'),
 'attack_punch_02': (25, False, 'Left uppercut with rising fist and torso recoil'),
 'attack_kick': (29, False, 'Side kick with hip turn and one-leg balance'),
 'crouch_idle': (49, True, 'Low cautious guard, looking left and right'),
 'crouch_walk': (29, True, 'Sneaking tiptoe steps with hands held forward'),
 'victory': (49, False, 'Double fist pump with a small celebratory body bounce'),
 'taunt_victory': (61, False, 'Overhead wave followed by a playful bow'),
 'climb': (33, True, 'Alternating high grips and opposite knee lifts'),
 'climb_end': (37, False, 'Pull-up, torso over the ledge and deliberate foot placement'),
 'swim_idle': (49, True, 'Upright treading with sculling hands and alternating feet'),
 'swim': (33, True, 'Horizontal breaststroke with wide sweeps and paired leg kicks'),
 'death': (61, False, 'Stagger, knee buckle and sideways fall, held final pose'),
}

def ease(v):
 v = max(0.0, min(1.0, v))
 return v*v*(3-2*v)

def peak(u, a, b, c):
 return ease((u-a)/(b-a)) if u <= b else 1-ease((u-b)/(c-b))

def target(name, position):
 p = rig.pose.bones[name]
 # All IK controls are parented to CTRL_Root. Work in its unposed rig space.
 p.location = p.bone.matrix_local.to_3x3().inverted() @ (Vector(position)-p.bone.head_local)

def rotate(name, pitch=0, roll=0, yaw=0):
 p = rig.pose.bones[name]
 rest = p.bone.matrix_local.to_quaternion()
 p.rotation_quaternion = rest.conjugated() @ Euler((pitch,roll,yaw),'XYZ').to_quaternion() @ rest

# Final assignment choreography. Independent curves, not edits to template clips.
specs.update({
 'idle':(81,True,'Relaxed hip sway and a slow curious nod'),
 'attack_idle':(41,True,'Side-on martial arts guard with a low leading palm'),
 'walk':(29,True,'Relaxed heel-to-toe walk with loose wrists'),
 'run':(19,True,'Upright bounding run with pumping bent arms'),
 'jump':(29,False,'Forward reach on takeoff, elbows tucked in flight, soft landing'),
 'dash':(23,False,'Low skating lunge with opposite hands'),
 'attack_punch_01':(23,False,'Leading left straight with sharp extension'),
 'attack_punch_02':(27,False,'Right descending hook following the left straight'),
 'attack_kick':(31,False,'Left front snap kick with counterbalancing guard'),
 'crouch_idle':(57,True,'Deep squat with hands resting near knees'),
 'crouch_walk':(33,True,'Wide low stealth steps with asymmetric arm guard'),
 'victory':(61,False,'Taunt 1: cheeky salute and outward acknowledgement'),
 'taunt_victory':(73,False,'Taunt 2: alternating disco points with hip sway'),
 'taunt_3':(65,False,'Taunt 3: chest tap then proud superhero stance'),
 'taunt_4':(73,False,'Taunt 4: theatrical bow with arms opening'),
 'climb':(37,True,'Compact rung pulls with deliberate opposite knee lifts'),
 'climb_end':(41,False,'Left hand plants, right knee steps over the rim'),
 'swim_idle':(57,True,'Slow outward hand sculling and frog-leg tread'),
 'swim':(37,True,'Alternating front crawl with flutter kick'),
 'death':(73,False,'Dizzy recoil then backward collapse with still final pose')})

def author(name,u):
 ph=TAU*u
 hands={'L':[.30,-.04,.42],'R':[-.30,-.04,.42]}
 feet={'L':[.135,0,.028],'R':[-.135,0,.028]}
 hips=[0,0,.35]; chest=[0,0,0]; head=[0,0,0]; root=[0,0,0]; height=0
 if name=='idle':
  hips[0]=.012*math.sin(ph); hips[2]+=.004*math.cos(2*ph)
  chest[1]=-.03*math.sin(ph); head=[.07*math.sin(ph),0,.07*math.sin(2*ph)]
  hands['L'][1]=-.075; hands['R'][2]+=.012*math.sin(ph)
 elif name=='attack_idle':
  hips=[.012*math.sin(ph),.015,.32+.004*math.cos(2*ph)]
  chest=[.05,0,-.17]; head[2]=.12
  hands={'L':[.18,-.29,.52],'R':[-.20,-.18,.65]}
  feet['L'][1]=-.05; feet['R'][1]=.05
 elif name in {'walk','run','crouch_walk'}:
  fast=name=='run'; low=name=='crouch_walk'
  stride=.155 if fast else .07 if low else .12
  lift=.095 if fast else .022 if low else .038
  hips=[.012*math.sin(ph),0,(.22 if low else .345)+(.015 if fast else .006)*math.cos(2*ph)]
  chest=[.11 if fast else .20 if low else .025,0,.055*math.sin(ph)]
  head[2]=-.025*math.sin(ph)
  for side,sgn in [('L',1),('R',-1)]:
   p=ph+(0 if side=='L' else math.pi)
   feet[side]=[sgn*(.15 if low else .13),stride*math.cos(p),.028+lift*max(0,math.sin(p))]
   if low: hands[side]=[sgn*.23,-.14-.04*math.cos(p),.39+sgn*.04]
   elif fast: hands[side]=[sgn*.24,-.13-.11*math.cos(p),.57+.05*math.cos(p)]
   else: hands[side]=[sgn*.29,-.025-.075*math.cos(p),.42+.012*math.sin(p)]
 elif name=='crouch_idle':
  hips=[.006*math.sin(ph),.015,.22+.003*math.cos(ph)]
  chest=[.22,0,.025*math.sin(ph)]; head[2]=.08*math.sin(ph)
  hands={'L':[.24,-.14,.31],'R':[-.24,-.14,.31]}
 elif name=='jump':
  load=peak(u,0,.14,.30); air=peak(u,.18,.47,.80); land=peak(u,.72,.86,1)
  hips[2]-=.065*load+.045*land; chest[0]=.18*load+.08*air+.15*land
  for side,sgn in [('L',1),('R',-1)]:
   hands[side]=[sgn*(.30-.08*air),-.04-.20*air,.42-.06*load+.20*air]
   feet[side]=[sgn*.13,.06*air,.028+.09*air]
 elif name=='dash':
  drive=peak(u,.05,.37,.85); wind=peak(u,0,.13,.30)
  hips[2]-=.045*drive+.025*wind; chest[0]=.29*drive
  hands={'L':[.25,-.04-.21*drive,.42+.13*drive],'R':[-.27,-.04+.18*drive,.42]}
  feet['L'][1]=-.11*drive; feet['R'][1]=.11*drive
 elif name.startswith('attack_punch'):
  wind=peak(u,0,.19,.39); hit=peak(u,.22,.40,.78)
  hips[2]=.33-.013*wind; hands={'L':[.18,-.26,.56],'R':[-.20,-.19,.64]}
  feet['L'][1]=-.04; feet['R'][1]=.04
  if name.endswith('01'):
   chest=[.05+.09*hit,0,.14*wind-.24*hit]
   hands['L']=[.18-.07*hit,-.26+.06*wind-.16*hit,.56+.07*hit]
  else:
   chest=[.04+.11*hit,0,-.16*wind+.29*hit]
   hands['R']=[-.20+.14*hit,-.19+.04*wind-.16*hit,.64+.055*wind-.13*hit]
  head[2]=-.5*chest[2]
 elif name=='attack_kick':
  load=peak(u,.04,.27,.52); hit=peak(u,.27,.46,.82)
  hips=[-.025*hit,0,.335]; chest=[-.11*hit,-.07*hit,.12*hit]
  feet['L']=[.13,-.25*hit,.028+.13*load+.17*hit]
  hands={'L':[.24,-.19,.61],'R':[-.24,-.18,.62]}
 elif name in {'victory','taunt_victory','taunt_3','taunt_4'}:
  a=peak(u,.02,.25,.96)
  if name=='victory':
   salute=peak(u,.03,.25,.62); out=peak(u,.42,.65,.96)
   hands['R']=[-.30+.13*salute-.07*out,-.04-.13*salute,.42+.35*salute+.21*out]
   head[1]=-.1*salute; chest[2]=.08*out
  elif name=='taunt_victory':
   hips[0]=.032*a*math.sin(3*ph); chest[1]=-.12*a*math.sin(3*ph)
   for side,sgn in [('L',1),('R',-1)]:
    high=(.5+.5*sgn*math.sin(3*ph))*a
    hands[side]=[sgn*(.30+.08*a),-.04-.06*a,.42+.40*high]
  elif name=='taunt_3':
   tap=peak(u,.03,.24,.52); proud=peak(u,.42,.65,.96)
   hands['R']=[-.30+.21*tap,-.04-.16*tap,.42+.22*tap]
   for side,sgn in [('L',1),('R',-1)]:
    hands[side][0]*=1-.20*proud; hands[side][2]+=.06*proud
   chest[0]=-.11*proud; head[0]=-.10*proud
  else:
   bow=peak(u,.10,.48,.88)
   chest[0]=.43*bow; head[0]=.14*bow; hips[2]-=.025*bow
   for side,sgn in [('L',1),('R',-1)]: hands[side]=[sgn*(.30+.12*bow),-.04-.12*bow,.42+.12*bow]
 elif name=='climb':
  hips=[.008*math.sin(ph),0,.325+.012*math.cos(2*ph)]; chest=[.16,0,.06*math.sin(ph)]
  for side,sgn in [('L',1),('R',-1)]:
   p=ph+(0 if side=='L' else math.pi)
   hands[side]=[sgn*.18,-.24,.73+.10*math.cos(p)]
   feet[side]=[sgn*.13,-.055-.04*math.cos(p),.105-.065*math.cos(p)]
 elif name=='climb_end':
  pull=peak(u,0,.35,.80); settle=ease((u-.60)/.40); step=peak(u,.25,.53,.87)
  hips=[0,-.035*pull,.325+.025*settle]; chest[0]=.27*pull
  hands={'L':[.20,-.25+.18*settle,.75-.33*settle],'R':[-.20,-.25+.18*settle,.70-.28*settle]}
  feet['R']=[-.13,-.12*step,.028+.17*step]; feet['L'][2]+=.04*pull
 elif name=='swim_idle':
  hips[2]=.34+.007*math.cos(2*ph); chest[0]=-.06
  for side,sgn in [('L',1),('R',-1)]:
   hands[side]=[sgn*(.30+.06*math.sin(ph)),-.11-.045*math.cos(ph),.45+.025*math.cos(ph)]
   feet[side]=[sgn*(.13+.04*math.sin(ph)**2),.035*math.cos(ph),.028+.025*math.sin(ph)**2]
 elif name=='swim':
  root[0]=math.radians(75); chest[2]=.05*math.sin(ph)
  for side,sgn in [('L',1),('R',-1)]:
   p=ph+(0 if side=='L' else math.pi)
   hands[side]=[sgn*(.24+.08*math.sin(p)**2),-.08-.12*math.sin(p),.60+.20*math.cos(p)]
   feet[side]=[sgn*.13,.045*math.sin(p),.028+.02*math.cos(p)]
 elif name=='death':
  dizzy=peak(u,.02,.20,.43); fall=ease((u-.28)/.43)
  hips[2]-=.055*dizzy; chest[0]=-.12*dizzy; head[2]=.22*dizzy
  root[0]=-math.radians(88)*fall; height=.18*fall
  for side,sgn in [('L',1),('R',-1)]: hands[side]=[sgn*(.30+.035*fall),-.04+.05*fall,.42+.08*dizzy]
 target('CTRL_Hips',hips)
 for side in ['L','R']:
  target('CTRL_Hand_IK.'+side,hands[side]); target('CTRL_Foot_IK.'+side,feet[side])
 rotate('DEF_Chest',*chest); rotate('DEF_Head',*head); rotate('CTRL_Root',*root)
 rig.pose.bones['CTRL_Root'].location=rig.data.bones['CTRL_Root'].matrix_local.to_3x3().inverted() @ Vector((0,0,height))


# Adapt the choreography to Finn's own proportions, then author distinct combat and gestures.
base_author=author
specs.update({
 'idle':(97,True,'Finn: relaxed adventurer stance, shoulder roll and curious nod'),
 'walk':(25,True,'Finn: grounded heel-to-toe stride, loose opposite arm swing'),
 'run':(15,True,'Finn: forward adventure sprint with high recovery knees'),
 'crouch_walk':(33,True,'Finn: deep stealth steps with forward palms'),
 'crouch_idle':(57,True,'Finn: compact low guard with head below the 1m capsule'),
 'attack_punch_01':(25,False,'Finn: right straight jab with torso twist'),
 'attack_punch_02':(29,False,'Finn: left rising body hook, following the right jab'),
 'attack_kick':(31,False,'Finn: right front kick with braced opposite arm'),
 'jump':(29,False,'Finn: crouched anticipation, one fist leading the leap and soft landing'),
 'dash':(23,False,'Finn: low forward shoulder burst with staggered legs'),
 'victory':(65,False,'Taunt 1: friendly right-hand wave'),
 'taunt_victory':(73,False,'Taunt 2: two proud chest taps and a wide hero stance'),
 'taunt_3':(69,False,'Taunt 3: alternating overhead victory punches'),
 'taunt_4':(81,False,'Taunt 4: side-to-side dance with diagonal pointing'),
 'death':(81,False,'Finn: stagger, knee collapse and backward fall, held at the end')})

def current_target(name):
 p=rig.pose.bones[name]
 return p.bone.head_local+p.bone.matrix_local.to_3x3()@p.location

def author(name,u):
 base_author(name,u)
 for p in rig.pose.bones:
  if p.name.startswith(('CTRL_Hand_IK','CTRL_Foot_IK','CTRL_Hips')):
   pos=current_target(p.name)
   if p.name=='CTRL_Hips': pos=Vector((pos.x*1.5,pos.y*1.5,.74+(pos.z-.35)*1.8))
   elif 'Hand' in p.name: pos=Vector((pos.x*1.6,pos.y*1.65,pos.z*1.9+.045))
   else: pos=Vector((pos.x*1.075,pos.y*1.6,.075+(pos.z-.028)*1.6))
   target(p.name,pos)
 rig.pose.bones['CTRL_Root'].location*=1.85
 ph=TAU*u
 if name=='idle':
  target('CTRL_Hips',(.012*math.sin(ph),0,.745+.004*math.cos(2*ph)))
  target('CTRL_Hand_IK.L',(.43,-.025,.78+.012*math.sin(ph)))
  target('CTRL_Hand_IK.R',(-.40,.025,.80-.012*math.sin(ph)))
  rotate('DEF_Chest',0,.025*math.sin(ph),.025*math.sin(2*ph))
  rotate('DEF_Head',.045*math.sin(ph),0,.06*math.sin(ph))
 if name in {'walk','run','crouch_walk'}:
  fast=name=='run';low=name=='crouch_walk'
  stride=.42 if fast else .15 if low else .30
  lift=.15 if fast else .035 if low else .065
  target('CTRL_Hips',(.012*math.sin(ph),0,(.595 if fast else .33 if low else .684)+(.012 if fast else .004)*math.cos(2*ph)))
  rotate('DEF_Chest',.24 if fast else .32 if low else .035,0,.065*math.sin(ph))
  for side,sgn in [('L',1),('R',-1)]:
   q=(u+(0 if side=='L' else .5))%1
   if q<.5: y=-stride+4*stride*q; z=.075
   else:
    swing=(q-.5)*2;y=stride-2*stride*ease(swing);z=.075+lift*math.sin(math.pi*swing)**2
   target('CTRL_Foot_IK.'+side,(sgn*.145,y,z))
   p=ph+(0 if side=='L' else math.pi)
   if low: h=(sgn*.34,-.23-.03*math.cos(p),.63)
   elif fast:h=(sgn*.36,-.18-.22*math.cos(p),1.03+.055*math.sin(p))
   else:h=(sgn*.44,-.02-.17*math.cos(p),.80+.02*math.sin(p))
   target('CTRL_Hand_IK.'+side,h)
 if name=='crouch_idle':
  target('CTRL_Hips',(.004*math.sin(ph),.01,.32+.003*math.cos(ph)))
  rotate('DEF_Chest',.32,0,.025*math.sin(ph))
  for side,sgn in [('L',1),('R',-1)]:target('CTRL_Hand_IK.'+side,(sgn*.32,-.23,.60))
 if name=='attack_idle' or name.startswith('attack_punch'):
  target('CTRL_Hips',(.008*math.sin(ph) if name=='attack_idle' else 0,0,.68))
  hands={'L':[.34,-.32,1.10],'R':[-.34,-.29,1.13]}
  twist=-.13
  if name.startswith('attack_punch'):
   wind=peak(u,0,.18,.38); hit=peak(u,.23,.41,.80)
   if name.endswith('01'):
    hands['R']=[-.34+.11*hit,-.29+.08*wind-.34*hit,1.13+.04*hit]
    twist=-.13-.16*wind+.30*hit
   else:
    hands['L']=[.34-.09*hit,-.32+.07*wind-.19*hit,1.10-.20*wind+.12*hit]
    twist=-.13+.16*wind-.28*hit
  for side in ['L','R']:target('CTRL_Hand_IK.'+side,hands[side])
  rotate('DEF_Chest',.06,0,twist);rotate('DEF_Head',0,0,-twist*.45)
 if name=='attack_kick':
  load=peak(u,.03,.26,.52); hit=peak(u,.27,.46,.84)
  target('CTRL_Hips',(.045*hit,0,.68));rotate('DEF_Chest',-.15*hit,.05*hit,-.10*hit)
  target('CTRL_Foot_IK.R',(-.145,-.39*hit,.075+.18*load+.28*hit))
  target('CTRL_Foot_IK.L',(.145,0,.075))
  target('CTRL_Hand_IK.L',(.34,-.27,1.14));target('CTRL_Hand_IK.R',(-.36,-.17,1.10))
 if name=='jump':
  air=peak(u,.18,.47,.80)
  target('CTRL_Hand_IK.R',(-.34,-.10-.10*air,.84+.43*air))
  target('CTRL_Hand_IK.L',(.39,-.05+.07*air,.81+.11*air))
 if name in {'victory','taunt_victory','taunt_3','taunt_4'}:
  a=peak(u,.03,.27,.96)
  target('CTRL_Hips',(0,0,.74));rotate('DEF_Chest');rotate('DEF_Head')
  target('CTRL_Hand_IK.L',(.43,-.025,.80));target('CTRL_Hand_IK.R',(-.43,-.025,.80))
  if name=='victory':
   target('CTRL_Hand_IK.R',(-.43-.09*a*math.sin(4*ph),-.025-.10*a,.80+.58*a))
   rotate('DEF_Head',0,-.06*a,-.07*a)
  elif name=='taunt_victory':
   tap=a*(.5+.5*math.cos(3*ph));proud=peak(u,.46,.69,.96)
   target('CTRL_Hand_IK.R',(-.43+.34*tap,-.025-.23*tap,.80+.33*tap))
   target('CTRL_Hand_IK.L',(.43-.07*proud,-.025,.80+.04*proud))
   rotate('DEF_Chest',-.09*proud)
  elif name=='taunt_3':
   for side,sgn in [('L',1),('R',-1)]:
    pulse=a*(.6+.4*sgn*math.sin(3*ph))
    target('CTRL_Hand_IK.'+side,(sgn*(.43-.08*a),-.025-.10*a,.80+.62*pulse))
   target('CTRL_Hips',(0,0,.74+.025*a*math.sin(3*ph)**2))
  else:
   swing=a*math.sin(3*ph)
   target('CTRL_Hips',(.065*swing,0,.71+.025*a*math.cos(6*ph)))
   rotate('DEF_Chest',0,-.16*swing,.10*swing)
   for side,sgn in [('L',1),('R',-1)]:
    target('CTRL_Hand_IK.'+side,(sgn*(.43+.09*a),-.025-.15*a,.80+.43*a*(.5+.5*sgn*math.sin(3*ph))))

def update_deformation_bones():
 bpy.context.view_layer.update()
 evaluated=rig.evaluated_get(bpy.context.evaluated_depsgraph_get())
 for p in rig.pose.bones:
  if '.deform_' not in p.name:continue
  source,index=p.name.rsplit('.deform_',1)
  e=evaluated.pose.bones[source]
  deform=e.bbone_segment_matrix(int(index),rest=False)@e.bbone_segment_matrix(int(index),rest=True).inverted()
  result=e.matrix@deform@e.bone.matrix_local.inverted()@p.bone.matrix_local
  # Keep the curve position/tangent, but derive twist from the rest frame.
  # Blender's automatic B-bone roll can flip 180 degrees as an arm crosses its rest axis.
  reference=e.matrix.to_quaternion()@e.bone.matrix_local.to_quaternion().inverted()@p.bone.matrix_local.to_quaternion()
  tangent=(e.matrix.to_3x3()@e.bbone_segment_matrix(int(index),rest=False).to_3x3().col[1]).normalized()
  rotation=(reference@Vector((0,1,0))).rotation_difference(tangent)@reference
  p.matrix=Matrix.LocRotScale(result.translation,rotation,result.to_scale())
 bpy.context.view_layer.update()

manifest=[]
for old in list(bpy.data.actions):bpy.data.actions.remove(old)
for name,(frames,loop,description) in specs.items():
 action=bpy.data.actions.new('FINN20_'+name);action.use_fake_user=True
 rig.animation_data_create();rig.animation_data.action=action
 for frame in range(1,frames+1):
  bpy.context.scene.frame_set(frame)
  for p in rig.pose.bones:
   p.rotation_mode='QUATERNION';p.location=(0,0,0);p.rotation_quaternion=(1,0,0,0);p.scale=(1,1,1)
  author(name,(frame-1)/(frames-1));update_deformation_bones()
  if name=='death':
   # Ground the collapsing skinned mesh, rather than keeping a standing root-height offset.
   deps=bpy.context.evaluated_depsgraph_get();mesh=bpy.data.objects['Finn_Mesh'].evaluated_get(deps)
   lowest=min((mesh.matrix_world@v.co).z for v in mesh.data.vertices)
   root=rig.pose.bones['CTRL_Root']
   root.location+=root.bone.matrix_local.to_3x3().inverted()@Vector((0,0,-lowest))
   bpy.context.view_layer.update();update_deformation_bones()
  for p in rig.pose.bones:
   for channel in ['location','rotation_quaternion','scale']:p.keyframe_insert(data_path=channel,frame=frame,group=p.name)
 for layer in action.layers:
  for strip in layer.strips:
   for bag in strip.channelbags:
    for fc in bag.fcurves:
     for key in fc.keyframe_points:key.interpolation='LINEAR'
 manifest.append({'clip':name,'action':action.name,'frames':frames,'fps':24,'loop':loop,'description':description})
rig.animation_data.action=bpy.data.actions['FINN20_idle'];rig.animation_data.action_slot=rig.animation_data.action.slots[0]
bpy.context.scene.frame_start=1;bpy.context.scene.frame_end=97;bpy.context.scene.frame_set(1)
bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode!='OBJECT' else None
bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.wm.save_as_mainfile(filepath=BASE+'/Finn_Final20.blend')
open(BASE+'/Tools/finn20_manifest.json','w').write(json.dumps(manifest,indent=2))
os.makedirs(BASE+'/Assets/Animations/FinnFinal20',exist_ok=True)
for item in manifest:
 a=bpy.data.actions[item['action']];rig.animation_data.action=a;rig.animation_data.action_slot=a.slots[0]
 bpy.context.scene.frame_start=1;bpy.context.scene.frame_end=item['frames'];bpy.context.scene.frame_set(1)
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.data.objects['Finn_Mesh'].select_set(True);bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.fbx(filepath=BASE+'/Assets/Animations/FinnFinal20/'+item['clip']+'.fbx',use_selection=True,object_types={'ARMATURE','MESH'},global_scale=1.0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,use_armature_deform_only=False,bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,bake_anim_step=1,bake_anim_simplify_factor=0,path_mode='AUTO')
print('FINN AUTHORED AND EXPORTED',len(manifest),'clips,',len(rig.pose.bones),'bones')
