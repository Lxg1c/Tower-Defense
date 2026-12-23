"""Blender 5.x, --background --factory-startup --python Tools/Armory/BuildR07.py.
Coordinates below are metres in the robot's local frame (right, up, forward).
Export flat-shaded batches with vertex paint, one renderer per rigid part.
"""
import bpy
import math
import json
from pathlib import Path
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
work = root / 'Temp' / 'R07'
work.mkdir(exist_ok=True, parents=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
palette = {
    'case': '737283', 'edge': '9796a5', 'shadow': '393747', 'joint': '252331',
    'bore': '11101c', 'steel': '555568', 'amber': 'ff9c26', 'lilac': 'd7adff',
    'cyan': '27f7ff', 'ice': '499bff', 'spark': 'c9fcff'
}
mats = {}
for key, value in palette.items():
    m = bpy.data.materials.new(name=key)
    rgb = tuple((channel / 255.0) ** 2.2 for channel in bytes.fromhex(value))
    m.diffuse_color = (*rgb, 1)
    mats[key] = m

parts = []
def finish(color, bevel):
    obj = bpy.context.object
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mats[color])
    if bevel:
        mod = obj.modifiers.new('Chamfer', 'BEVEL')
        mod.width = bevel
        mod.segments = 1
        mod.limit_method = 'ANGLE'
        mod.angle_limit = math.radians(42)
        bpy.ops.object.modifier_apply(modifier=mod.name)
    parts.append((obj,color))

def box(x,y,z,w,h,d,c='case',b=.018,roll=0,tilt=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,z,y),rotation=(tilt,roll,0))
    bpy.context.object.scale = (w,d,h)
    finish(c,b)

def tube(x,y,z,r,d,c='case',n=12,b=.008):
    bpy.ops.mesh.primitive_cylinder_add(vertices=n, radius=r, depth=d, location=(x,z,y),
        rotation=(math.pi/2, math.pi/n, 0))
    finish(c,b)

def save(name):
    verts,colors,indices = [],[],[]
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.update()
    for obj,key in parts:
        obj.select_set(True)
        mat = obj.matrix_world
        rgb = list(bytes.fromhex(palette[key]))
        emissive = key in ('amber','lilac','cyan','ice','spark')
        for face in obj.data.polygons:
            offset = len(verts)
            for i in face.vertices:
                p = mat @ obj.data.vertices[i].co
                verts.append(dict(x=round(p.x,5),y=round(p.z,5),z=round(p.y,5)))
                colors.append(dict(r=rgb[0],g=rgb[1],b=rgb[2],a=255 if emissive else 0))
            for j in range(1,len(face.vertices)-1):
                indices.extend([offset,offset+j+1,offset+j])
    bpy.context.view_layer.objects.active = parts[0][0]
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = name
    obj.location.x += (len(bpy.context.scene.objects)-1)*3.7
    parts.clear()
    (work/(name+'.json')).write_text(json.dumps(dict(vertices=verts,colors=colors,indices=indices)))
    print(name,len(indices)//3,'triangles')

def mount(accent):
    tube(0,0,-.26,.36,.91,'steel',10,.028)
    tube(0,0,-.56,.39,.19,'case',10,.023)
    tube(0,0,-.44,.362,.038,accent,10,0)
    tube(0,0,.07,.38,.16,'joint',10,.014)
    box(0,.29,-.13,.45,.17,.81,'case',.05)
    for x in (-.11,0,.11):
        box(x,.377,-.2,.056,.014,.20,'joint',0)
    box(0,.38,.056,.29,.012,.055,accent,.002)
    for s in (-1,1):
        box(s*.329,0,-.22,.09,.38,.42,'shadow',.03)
        for h in (-.085,.02,.125):
            box(s*.377,h,-.22,.016,.034,.22,accent,0)

mount('lilac')
box(0,0,.36,.69,.50,.53,'shadow',.060)
save('Twin')
# The two sliding barrels share one mesh, mounted at +/-0.205 m.
x = 0
tube(x,0,.61,.201,.98,'steel',8,.012)
box(x,.18,.61,.212,.077,.79,'case',.023)
box(x,.224,.59,.056,.015,.59,'lilac',0)
tube(x,0,1.075,.23,.345,'case',8,.023)
tube(x,0,1.255,.193,.055,'joint',12,.005)
tube(x,0,1.287,.157,.02,'lilac',16,0)
tube(x,0,1.301,.129,.015,'bore',16,0)
box(x,.23,1.08,.105,.018,.115,'lilac',0)
save('TwinBarrel')

mount('cyan')
tube(0,0,.30,.31,.40,'case',12,.02)
tube(0,0,.486,.315,.046,'cyan',12,0)
tube(0,0,.57,.292,.12,'shadow')
tube(0,0,.63,.235,.06,'joint')
save('Rotor')
for i in range(3):
    a=math.pi*2*i/3
    x,y=math.sin(a)*.143,math.cos(a)*.143
    tube(x,y,.93,.094,.72,'steel',10,.012)
    tube(x,y,1.225,.108,.13,'joint',10,.006)
    tube(x,y,1.295,.077,.018,'cyan',10,0)
    tube(x,y,1.307,.053,.012,'bore',10,0)
tube(0,0,.96,.265,.11,'shadow',12,.012)
tube(0,0,.956,.268,.024,'cyan',12,0)
save('RotorBarrels')

mount('ice')
box(0,0,.33,.50,.53,.42,'shadow',.06)
for s in (-1,1):
    box(0,s*.226,.80,.405,.16,1.01,'steel',.045)
    box(0,s*.303,.819,.31,.054,.77,'edge',.022)
    box(0,s*.334,.839,.14,.012,.687,'ice',0)
    box(0,s*.226,1.30,.31,.046,.026,'cyan',.008)
    box(0,s*.142,.92,.17,.025,.66,'cyan',0)
tube(0,0,.59,.123,.23,'ice',10)
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=.132,location=(0,1.165,0))
finish('spark',0)
save('Frost')

for s in (-1,1):
    box(s*1.03,1.345,-.15,.84,.225,.95,'shadow',.089,roll=s*.18)
    box(s*1.03,1.446,-.15,.775,.162,.838,'case',.065,roll=s*.18)
    box(s*1.03,1.364,.326,.56,.035,.035,'amber',0,roll=s*.18)
    box(s*1.415,1.29,-.11,.037,.045,.58,'amber',.006)
    for z in (-.33,-.18,-.03):
        box(s*1.12,1.511,z,.25,.024,.069,'joint',.005,roll=s*.18)
    box(s*.65,.109,1.015,.53,.24,.31,'steel',.06,roll=s*.10)
    box(s*.65,.12,1.17,.305,.042,.022,'amber',.005,roll=s*.10)
box(0,.116,1.188,.88,.283,.28,'case',.055)
box(0,.116,1.333,.56,.045,.02,'joint',0)
save('Bastion')

for s in (-1,1):
    box(s*.70,1.31,-.49,.156,.37,.87,'steel',.04,tilt=-.40)
    box(s*.70,1.612,-.91,.094,.164,.76,'cyan',.032,tilt=-.60)
    box(s*.70,1.547,-.91,.13,.094,.76,'edge',.022,tilt=-.60)
    box(s*1.01,.016,.69,.286,.19,.68,'steel',.05)
    box(s*1.01,.018,1.033,.18,.052,.022,'cyan',0)
save('Courier')

for s in (-1,1):
    box(s*.655,.17,.986,.33,.37,.38,'shadow',.059)
    tube(s*.655,.18,1.18,.165,.132,'case',8)
    tube(s*.655,.18,1.257,.118,.043,'ice',8,0)
    tube(s*.655,.18,1.285,.072,.036,'spark',8,0)
box(0,.09,1.225,1.05,.165,.193,'steel',.04)
box(0,.09,1.329,.74,.056,.022,'cyan',0)
save('Aegis')
bpy.ops.wm.save_as_mainfile(filepath=str(work/'R07.blend'))
