import bpy, math, sys, os
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; OUT=a[0]; S=int(a[1])
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT,'Postibule_Concepts.blend'))
sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=S; sc.cycles.device='CPU'; sc.cycles.use_denoising=True
sc.render.resolution_x,sc.render.resolution_y=1400,900; sc.view_settings.view_transform='Standard'
w=bpy.data.worlds.new('W'); sc.world=w; w.use_nodes=True
w.node_tree.nodes['Background'].inputs['Color'].default_value=(0.012,0.014,0.022,1)
def light(n,rot,e,c):
    d=bpy.data.lights.new(n,'SUN'); d.energy=e; d.color=c; o=bpy.data.objects.new(n,d); sc.collection.objects.link(o); o.rotation_euler=[math.radians(x) for x in rot]
light('Key',(40,10,-35),3.5,(1,.95,.88)); light('Rim',(-55,0,160),2.5,(.55,.75,1)); light('Fill',(70,0,90),.6,(.9,.9,1))
cd=bpy.data.cameras.new('C'); cam=bpy.data.objects.new('C',cd); sc.collection.objects.link(cam); sc.camera=cam
def look(t,dist,yaw,pitch,lens=50):
    t=Vector(t); y,p=math.radians(yaw),math.radians(pitch)
    cam.location=t+Vector((math.sin(y)*math.cos(p),-math.cos(y)*math.cos(p),math.sin(p)))*dist
    cam.rotation_euler=(t-cam.location).to_track_quat('-Z','Y').to_euler(); cd.lens=lens
def show(name):
    for c in bpy.data.collections: c.hide_render = c.name != name
shots=[('Gravare','post_gravare.png',(0,-0.1,0),35,28,8.5),('Robotkammare','post_robotkammare.png',(0,-1,3.5),35,26,34),
       ('Forrad','post_forrad.png',(0,0,3.5),35,26,30),('Rela','post_rela.png',(0,0,4.5),35,18,20),
       ('Raffinaderi','post_raffinaderi.png',(0,0,3.0),30,30,36)]
for coll,fn,t,yaw,pitch,dist in shots:
    show(coll); look(t,dist,yaw,pitch); sc.render.filepath=os.path.join(OUT,fn); bpy.ops.render.render(write_still=True)

# lineup: miner scaled up beside the buildings, all in one shot
for c in bpy.data.collections: c.hide_render = False
offs={'Post_Robotkammare':(-22,0,0),'Post_Forrad':(0,6,0),'Post_Raffinaderi':(22,0,0),'Post_Rela':(10,-12,0),'Post_Gravare':(-6,-13,1.5)}
for n,o in offs.items():
    ob=bpy.data.objects[n]; ob.location=o
bpy.data.objects['Post_Gravare'].scale=(2.0,2.0,2.0)
look((0,-2,2),70,20,32,40); sc.render.filepath=os.path.join(OUT,'post_lineup.png'); bpy.ops.render.render(write_still=True)
