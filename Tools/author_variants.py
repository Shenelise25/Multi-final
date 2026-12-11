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

def author(name, u):
 phase = TAU*u
 hands = {'L': [0.32,-0.055,0.43], 'R': [-0.32,-0.055,0.43]}
 feet = {'L': [0.135,0,0.028], 'R': [-0.135,0,0.028]}
 hips = [0,0,0.36]
 chest = [0,0,0]
 head = [0,0,0]
 root_rotation = [0,0,0]
 root_height = 0

 if name == 'idle':
  hips[2] += 0.005*math.sin(phase)
  chest[1] = 0.025*math.sin(phase)
  head = [0.025*math.sin(2*phase),0.04*math.sin(phase),0.16*math.sin(phase)]
  hands['L'] = [0.29,-0.07,0.40+0.012*math.sin(phase)]
  hands['R'] = [-0.34,0.015,0.44-0.01*math.sin(phase)]

 elif name == 'attack_idle':
  hips = [0.012*math.sin(phase),0,0.335+0.008*math.cos(2*phase)]
  chest = [0.09,0,0.08*math.sin(phase)]
  hands = {'L':[0.22,-0.24,0.61+0.012*math.sin(phase)], 'R':[-0.22,-0.24,0.60-0.012*math.sin(phase)]}
  feet['L'][1], feet['R'][1] = -0.035, 0.035

 elif name in {'walk','run','crouch_walk'}:
  fast = name == 'run'
  low = name == 'crouch_walk'
  stride = 0.14 if fast else (0.065 if low else 0.105)
  lift = 0.075 if fast else (0.028 if low else 0.048)
  hips[2] = (0.235 if low else 0.325 if fast else 0.345) + 0.009*math.cos(2*phase)
  hips[0] = 0.009*math.sin(phase)
  chest = [0.26 if fast else 0.14 if low else 0.035,0,0.09*math.sin(phase)]
  for side, sign in [('L',1),('R',-1)]:
   p = phase if side == 'L' else phase+math.pi
   # Planted feet travel +Y, opposite to the character's -Y forward direction.
   feet[side] = [sign*0.135,stride*math.cos(p),0.028+lift*max(0,math.sin(p))]
   if low: hands[side] = [sign*0.26,-0.20+0.025*math.cos(p),0.43]
   elif fast: hands[side] = [sign*0.25,-0.15-0.095*math.cos(p),0.53+0.025*math.sin(p)]
   else: hands[side] = [sign*0.31,-0.04-0.11*math.cos(p),0.43+0.02*math.cos(p)]

 elif name == 'crouch_idle':
  hips = [0.006*math.sin(phase),0,0.235+0.004*math.cos(phase)]
  chest = [0.17,0,0]
  head[2] = 0.18*math.sin(phase)
  hands = {'L':[0.25,-0.19,0.43], 'R':[-0.25,-0.19,0.43]}

 elif name.startswith('attack_punch'):
  wind = peak(u,0,0.20,0.40)
  hit = peak(u,0.22,0.48,0.78)
  recovery = 1-ease((u-0.76)/0.24)
  hips[2] = 0.335-0.014*wind+0.012*hit
  hands = {'L':[0.22,-0.24,0.59], 'R':[-0.22,-0.24,0.59]}
  if name.endswith('01'):
   chest = [0.07+0.10*hit,0,-0.18*wind+0.30*hit]
   hands['R'] = [-0.22+0.10*hit,-0.24+0.08*wind-0.17*hit,0.59+0.045*hit]
   hands['L'][1] = -0.23
  else:
   chest = [0.06-0.15*hit,0,0.14*wind-0.27*hit]
   hands['L'] = [0.22-0.075*hit,-0.24-0.10*hit,0.59-0.16*wind+0.17*hit]
   hands['R'][2] += 0.015*wind
  head[2] = -chest[2]*0.4

 elif name == 'attack_kick':
  chamber = peak(u,0.08,0.30,0.58)
  strike = peak(u,0.28,0.52,0.82)
  hips = [-0.035*strike,0,0.33]
  chest = [-0.10*strike,0.14*strike,-0.30*strike]
  feet['R'] = [-0.135-0.14*strike,-0.15*strike,0.028+0.12*chamber+0.22*strike]
  hands = {'L':[0.24,-0.22,0.60], 'R':[-0.26,0.04*strike-0.20,0.57]}

 elif name == 'jump':
  squash = peak(u,0,0.13,0.28)
  air = peak(u,0.16,0.48,0.82)
  landing = peak(u,0.72,0.87,1)
  hips[2] = 0.35-0.06*squash-0.04*landing
  chest[0] = 0.18*squash-0.07*air+0.12*landing
  for side, sign in [('L',1),('R',-1)]:
   hands[side] = [sign*(0.30+0.06*air),-0.05-0.08*air,0.43-0.05*squash+0.38*air]
   feet[side] = [sign*(0.135+0.025*air),0.035*air,0.028+0.075*air]

 elif name == 'dash':
  wind = peak(u,0,0.18,0.34)
  drive = peak(u,0.14,0.42,0.78)
  hips[2] = 0.35-0.055*wind-0.035*drive
  chest[0] = -0.10*wind+0.40*drive
  for side, sign in [('L',1),('R',-1)]:
   hands[side] = [sign*0.29,-0.06+0.19*drive,0.44-0.06*drive]
   feet[side] = [sign*0.135,sign*0.075*drive,0.028+0.018*drive]

 elif name == 'victory':
  lift = peak(u,0.08,0.34,0.87)
  pump = lift*(0.022*math.sin(6*phase))
  hips[2] += 0.018*lift*abs(math.sin(2*phase))
  chest[2] = 0.04*lift*math.sin(2*phase)
  for side,sign in [('L',1),('R',-1)]:
   hands[side] = [sign*(0.31-0.07*lift),-0.05-0.05*lift,0.43+0.42*lift+pump]

 elif name == 'taunt_victory':
  wave = peak(u,0.03,0.22,0.70)
  bow = peak(u,0.66,0.81,1)
  hands['L'] = [0.31+0.07*wave*math.sin(5*phase),-0.05-0.06*wave,0.43+0.42*wave]
  hands['R'] = [-0.28,-0.05-0.19*bow,0.43+0.05*bow]
  chest[0] = 0.36*bow
  head[0] = 0.18*bow

 elif name == 'climb':
  hips[2] = 0.33+0.012*math.cos(2*phase)
  chest = [0.12,0,0.075*math.sin(phase)]
  for side,sign in [('L',1),('R',-1)]:
   p = phase if side == 'L' else phase+math.pi
   hands[side] = [sign*0.20,-0.27,0.71+0.12*math.sin(p)]
   feet[side] = [sign*0.135,-0.045-0.045*math.sin(p),0.10-0.065*math.sin(p)]

 elif name == 'climb_end':
  pull = peak(u,0,0.37,0.82)
  settle = ease((u-0.65)/0.35)
  hips = [0,-0.055*pull,0.33-0.035*pull+0.03*settle]
  chest[0] = 0.32*pull
  hands = {'L':[0.21,-0.29+0.17*settle,0.76-0.31*settle], 'R':[-0.21,-0.29+0.17*settle,0.76-0.31*settle]}
  feet['L'] = [0.135,-0.12*pull,0.028+0.15*pull]
  feet['R'] = [-0.135,-0.09*pull,0.028+0.07*pull]

 elif name == 'swim_idle':
  hips[2] = 0.34+0.01*math.sin(2*phase)
  chest[0] = -0.04
  for side,sign in [('L',1),('R',-1)]:
   hands[side] = [sign*(0.32+0.04*math.cos(phase)),-0.12-0.07*math.sin(phase),0.46+0.025*math.cos(phase)]
   feet[side] = [sign*0.135,sign*0.06*math.cos(phase),0.028+0.02*math.sin(phase)**2]

 elif name == 'swim':
  root_rotation[0] = math.radians(72)
  hips[2] = 0.35
  sweep = (1-math.cos(phase))/2
  chest[0] = 0.025*math.sin(phase)
  for side,sign in [('L',1),('R',-1)]:
   hands[side] = [sign*(0.20+0.20*sweep),-0.08-0.10*math.sin(phase),0.82-0.32*sweep]
   feet[side] = [sign*(0.135+0.035*sweep),0.025*math.sin(phase),0.028+0.045*sweep]

 elif name == 'death':
  stagger = peak(u,0.02,0.20,0.45)
  fall = ease((u-0.30)/0.42)
  hips[2] = 0.36-0.055*stagger
  chest = [0.18*stagger,0,0.18*stagger]
  head[2] = -0.22*stagger
  root_rotation[1] = math.radians(86)*fall
  root_height = 0.18*fall
  hands = {'L':[0.31,-0.12*stagger,0.43+0.09*stagger], 'R':[-0.31,-0.12*stagger,0.43+0.06*stagger]}

 target('CTRL_Hips',hips)
 for side in ['L','R']:
  target('CTRL_Hand_IK.'+side,hands[side])
  target('CTRL_Foot_IK.'+side,feet[side])
 rotate('DEF_Chest',*chest)
 rotate('DEF_Head',*head)
 rotate('CTRL_Root',*root_rotation)
 # CTRL_Root local Y is rig-space Z.
 rig.pose.bones['CTRL_Root'].location = rig.data.bones['CTRL_Root'].matrix_local.to_3x3().inverted() @ Vector((0,0,root_height))

manifest = []
for name,(frames,loop,description) in specs.items():
 action = bpy.data.actions.new('V2_'+name)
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

rig.animation_data.action=bpy.data.actions['V2_idle']
rig.animation_data.action_slot=rig.animation_data.action.slots[0]
bpy.context.scene.frame_start=1
bpy.context.scene.frame_end=73
bpy.context.scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=BASE+'/Backups/Jake_Authored_Variants_Source.blend')
open(BASE+'/Tools/variants_manifest.json','w').write(json.dumps(manifest,indent=2))
print('AUTHORED',len(manifest),'independent motion variants at 24 FPS')
