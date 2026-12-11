"""Author original control-rig motion; no teacher animation curves are copied."""
import bpy, math, json, os
from mathutils import Vector, Euler, Quaternion

BASE = r'C:/Users/Enes/Desktop/final hw'
rig = bpy.data.objects['Jake_IK_Rig']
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

manifest = []
for name,(frames,loop,description) in specs.items():
 action = bpy.data.actions.new('V3_'+name)
 action.use_fake_user = True
 rig.animation_data_create()
 rig.animation_data.action = action
 for frame in range(1,frames+1):
  bpy.context.scene.frame_set(frame)
  for p in rig.pose.bones:
   p.rotation_mode = 'QUATERNION'
   p.location = (0,0,0)
   p.rotation_quaternion = (1,0,0,0)
   p.scale = (1,1,1)
  author(name,(frame-1)/(frames-1))
  for p in rig.pose.bones:
   for channel in ['location','rotation_quaternion','scale']:
    p.keyframe_insert(data_path=channel,frame=frame,group=p.name)
 # Dense samples use linear interpolation to prevent tangent overshoot near contact poses.
 for layer in action.layers:
  for strip in layer.strips:
   for bag in strip.channelbags:
    for fc in bag.fcurves:
     for key in fc.keyframe_points: key.interpolation='LINEAR'
 manifest.append({'clip':name,'action':action.name,'frames':frames,'fps':24,'loop':loop,'description':description})

rig.animation_data.action=bpy.data.actions['V3_idle']
rig.animation_data.action_slot=rig.animation_data.action.slots[0]
bpy.context.scene.frame_start=1
bpy.context.scene.frame_end=73
bpy.context.scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=BASE+'/Backups/Jake_Final20_Source.blend')
open(BASE+'/Tools/final20_manifest.json','w').write(json.dumps(manifest,indent=2))
print('AUTHORED',len(manifest),'independent motion variants at 24 FPS')
