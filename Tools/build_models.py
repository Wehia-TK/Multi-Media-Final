"""Builds every SceneSpeak model and exports it as FBX.
Run: blender -b --factory-startup -P Tools/build_models.py -- Assets/SceneSpeak/App/Resources/Models
Coordinates below are Unity's (X right, Y up, front faces -Z). The material called "Tint" takes the object's colour in the app.
"""
import bpy, sys, math, os, random
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1]
SHADES = {"Tint": (.6, .4, .3), "Wood": (.45, .28, .16), "Metal": (.55, .57, .6), "Dark": (.05, .05, .06), "Light": (.92, .9, .86),
          "Leaf": (.2, .45, .22), "Trunk": (.3, .19, .11), "Glow": (1, .85, .5), "Glass": (.25, .35, .42), "Clay": (.68, .36, .24), "Paper": (.95, .93, .86), "Screen": (.1, .16, .25), "Skin": (.85, .64, .5), "Mirror": (.75, .84, .9),
          "Window": (.2, .3, .4), "Stone": (.65, .63, .6), "Roof": (.5, .24, .18), "Rubber": (.06, .06, .06), "Chrome": (.8, .82, .84), "Cloth": (.88, .86, .82), "Door": (.3, .2, .14),
          "Tail": (.6, .05, .05), "Red": (.7, .05, .05), "Amber": (.8, .5, .05), "Green": (.05, .6, .2), "Asphalt": (.12, .12, .13)}
parts = []

def mat(n):
    m = bpy.data.materials.get(n) or bpy.data.materials.new(n)
    m.use_nodes = False; m.diffuse_color = (*SHADES[n], 1)
    return m

def finish(o, m, bevel=0, seg=2, smooth=True):
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if bevel:
        b = o.modifiers.new("b", 'BEVEL'); b.width = bevel; b.segments = seg; b.limit_method = 'ANGLE'
        bpy.ops.object.modifier_apply(modifier="b")
    o.data.materials.clear(); o.data.materials.append(mat(m))
    if smooth: bpy.ops.object.shade_auto_smooth(angle=math.radians(40))
    for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
    parts.append(o); return o

def P(x, y, z): return (-x, -z, y)   # Unity -> Blender

def box(x, y0, z, w, h, d, m="Tint", bevel=.012, tilt=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=P(x, y0 + h / 2, z), rotation=(tilt, 0, 0))
    o = bpy.context.object; o.scale = (w, d, h); return finish(o, m, min(bevel, w * .45, h * .45, d * .45), 3)

def cyl(x, y0, z, r, h, m="Tint", r2=None, bevel=0, n=40):
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r, radius2=r if r2 is None else r2, depth=h, location=P(x, y0 + h / 2, z))
    return finish(bpy.context.object, m, bevel)

def lying(x, y, z, r, w, m, axis='X', n=32, bevel=0):
    rot = (0, math.pi / 2, 0) if axis == 'X' else (math.pi / 2, 0, 0)
    bpy.ops.mesh.primitive_cylinder_add(vertices=n, radius=r, depth=w, location=P(x, y, z), rotation=rot)
    return finish(bpy.context.object, m, bevel)

def ball(x, y, z, rx, ry, rz, m="Tint", n=32):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=n, ring_count=n // 2, radius=1, location=P(x, y, z))
    o = bpy.context.object; o.scale = (rx, rz, ry); return finish(o, m)

def blob(x, y, z, r, m, rough=.18, sub=2, seed=0, flat=1.0):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=P(x, y, z))
    o = bpy.context.object; rnd = random.Random(seed); o.scale = (1, 1, flat)
    for v in o.data.vertices: v.co *= 1 + rnd.uniform(-rough, rough)
    return finish(o, m, smooth=False)

def lathe(profile, m="Tint", x=0, z=0, n=40):
    vs, fs = [], []
    for r, y in profile:
        for i in range(n):
            a = 2 * math.pi * i / n; vs.append(P(x + r * math.cos(a), y, z + r * math.sin(a)))
    for k in range(len(profile) - 1):
        for i in range(n):
            j = (i + 1) % n; fs.append((k * n + i, (k + 1) * n + i, (k + 1) * n + j, k * n + j))
    me = bpy.data.meshes.new("l"); me.from_pydata(vs, [], fs); me.update()
    o = bpy.data.objects.new("l", me); bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    return finish(o, m)

def legs(w, d, h, r, m="Wood", inset=0):
    for sx in (-1, 1):
        for sz in (-1, 1): cyl(sx * (w / 2 - r - inset), 0, sz * (d / 2 - r - inset), r * .7, h, m, r)

def prism(profile, x0, x1, m="Tint", bevel=0, seg=3, taper=0, y0=0):
    """Extrudes a side view, given as (z, y) points, across x. taper narrows it by that much per metre above y0."""
    n = len(profile); vs = []
    for x in (x0, x1):
        for z, y in profile: vs.append(P(x * (1 - taper * max(0, y - y0)), y, z))
    me = bpy.data.meshes.new("p"); me.from_pydata(vs, [], [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]); me.update()
    o = bpy.data.objects.new("p", me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    return finish(o, m, bevel, seg)

def carve(o, x, y, z, r, w):
    """Cuts a wheel arch."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=r, depth=w, location=P(x, y, z), rotation=(0, math.pi / 2, 0)); c = bpy.context.object
    b = o.modifiers.new("cut", 'BOOLEAN'); b.object = c; b.operation = 'DIFFERENCE'; b.solver = 'EXACT'
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.ops.object.modifier_apply(modifier="cut"); bpy.data.objects.remove(c, do_unlink=True)

def wheel(x, y, z, r, w):
    s = 1 if x > 0 else -1
    lying(x, y, z, r, w, "Rubber", bevel=w * .18, n=36); lying(x + s * w * .44, y, z, r * .66, w * .16, "Dark", n=28); lying(x + s * w * .5, y, z, r * .16, w * .1, "Chrome", n=14)
    for k in range(5):
        a = k * 2 * math.pi / 5; bpy.ops.mesh.primitive_cube_add(size=1, location=P(x + s * w * .5, y + math.cos(a) * r * .34, z + math.sin(a) * r * .34), rotation=(-a, 0, 0)); o = bpy.context.object; o.scale = (w * .08, r * .13, r * .62); finish(o, "Chrome", r * .02)
    bpy.ops.mesh.primitive_torus_add(major_radius=r * .66, minor_radius=r * .045, location=P(x + s * w * .5, y, z), rotation=(0, math.pi / 2, 0), major_segments=32, minor_segments=8); finish(bpy.context.object, "Chrome")

def table():
    box(0, .69, 0, 1.6, .06, .9, bevel=.02); box(0, .62, 0, 1.36, .07, .7, bevel=.006); legs(1.6, .9, .69, .04, "Tint", .05)
def desk():
    box(0, .7, 0, 1.4, .05, .7, bevel=.012); box(0, .69, .3, 1.3, .01, .02, "Metal")
    for s in (-1, 1):
        for z in (-.31, .31): box(s * .66, 0, z, .04, .7, .04, "Metal", .005)
        box(s * .66, .02, 0, .04, .03, .6, "Metal", .005)
def bench():
    for i in range(3): box(0, .4, -.155 + i * .155, 1.5, .05, .14, bevel=.012)
    for s in (-1, 1):
        for z in (-.18, .18): box(s * .7, 0, z, .06, .4, .06, "Metal", .008)
        box(s * .7, .36, 0, .06, .04, .4, "Metal", .008)
def chair():
    box(0, .4, 0, .5, .05, .5, bevel=.02); legs(.5, .5, .4, .024, "Tint", .01)
    for s in (-1, 1): box(s * .21, .45, .215, .04, .5, .035, bevel=.01)
    for y in (.58, .72, .85): box(0, y, .215, .4, .075, .025, bevel=.01)
def sofa():
    box(0, .08, 0, 2, .2, .9, bevel=.04)
    for s in (-1, 1): box(s * .4, .27, -.12, .8, .15, .64, bevel=.045); box(s * .4, .4, .26, .8, .42, .17, bevel=.06); box(s * .9, .1, 0, .2, .52, .9, bevel=.05)
    box(0, .1, .385, 2, .75, .13, bevel=.045)
    for sx in (-.9, .9):
        for z in (-.38, .38): cyl(sx, 0, z, .025, .09, "Wood")
def bed():
    box(0, .12, 0, 1.6, .16, 2.1, "Wood", .02); box(0, .05, 1.02, 1.6, .9, .06, "Wood", .025); box(0, .26, -.03, 1.54, .22, 2.02, "Light", .06)
    box(0, .33, -.36, 1.6, .17, 1.38, "Tint", .05)
    for s in (-1, 1): box(s * .38, .42, .72, .62, .12, .4, "Light", .055)
    for sx in (-.74, .74):
        for z in (-.98, .98): box(sx, 0, z, .07, .13, .07, "Wood")
def shelf():
    for s in (-1, 1): box(s * .485, 0, 0, .03, 1.8, .35, bevel=.004)
    box(0, 0, .165, .96, 1.8, .02, bevel=.002)
    rnd = random.Random(3)
    for i in range(6): box(0, .04 + i * .3464 if i < 5 else 1.772, 0, .96, .028, .34, bevel=.004)
    for i in range(5):
        x = -.44; y = .068 + i * .3464
        while x < (.1 if i % 2 else .3):
            w = rnd.uniform(.025, .05); box(x + w / 2, y, .02, w * .92, rnd.uniform(.19, .27), .2, rnd.choice(["Clay", "Glass", "Paper", "Leaf", "Dark"]), .003); x += w
def cabinet():
    box(0, .08, .01, 1, .79, .48, bevel=.01); box(0, .87, 0, 1, .03, .5, "Wood", .008); box(0, 0, .02, .92, .08, .42, "Dark", 0)
    for s in (-1, 1): box(s * .247, .11, -.236, .478, .73, .02, bevel=.008); cyl(s * .05, .42, -.246, .008, .14, "Metal")
def rug():
    box(0, 0, 0, 3, .014, 2, "Tint", .003); box(0, .001, 0, 2.8, .0165, 1.8, "Paper", .002); box(0, .002, 0, 2.7, .018, 1.7, "Tint", .002)
def lamp():
    cyl(0, 0, 0, .1, .025, "Metal", bevel=.006); cyl(0, .02, 0, .012, .28, "Metal"); ball(0, .33, 0, .045, .055, .045, "Glow")
    lathe([(.15, .24), (.1, .5), (.095, .5), (.145, .24)], "Tint")
def plant():
    lathe([(0, .0), (.1, 0), (.14, .22), (.15, .22), (.15, .25), (.125, .25), (.12, .21), (0, .21)], "Clay")
    for i in range(15):
        a = i * 2.4; t = i / 15; bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=1, location=P(math.cos(a) * (.13 - .05 * t), .33 + .27 * t, math.sin(a) * (.13 - .05 * t)), rotation=(0, 0, 0))
        o = bpy.context.object; o.scale = (.035, .012, .14); o.rotation_euler = (0, math.radians(38 - 25 * t), -a + math.pi); finish(o, "Tint")
def vase(): lathe([(0, 0), (.055, 0), (.095, .1), (.1, .15), (.075, .23), (.045, .28), (.06, .35), (.05, .35), (.036, .28), (.06, .2), (0, .06)], "Tint")
def book():
    box(0, 0, 0, .24, .006, .17, bevel=.001); box(0, .044, 0, .24, .006, .17, bevel=.001); box(.117, 0, 0, .006, .05, .17, bevel=.002); box(-.002, .006, 0, .226, .038, .158, "Paper", 0)
def cup():
    lathe([(0, 0), (.034, 0), (.043, .02), (.045, .12), (.04, .12), (.037, .015), (0, .012)], "Tint", x=-.015); cyl(-.015, .095, 0, .039, .004, "Wood")
    bpy.ops.mesh.primitive_torus_add(major_radius=.024, minor_radius=.005, location=P(.031, .062, 0), rotation=(math.pi / 2, 0, 0)); finish(bpy.context.object, "Tint")
def laptop():
    box(0, 0, -.02, .35, .016, .23, bevel=.005); box(0, .0155, -.0, .3, .002, .1, "Dark", 0); box(0, .0155, -.095, .1, .0015, .06, "Metal", 0)
    box(0, .012, .112, .35, .238, .01, bevel=.004, tilt=math.radians(-8)); box(0, .024, .1055, .325, .212, .003, "Screen", 0, tilt=math.radians(-8))
def tv():
    box(0, .06, .02, 1.2, .69, .05, "Tint", .01); box(0, .08, -.007, 1.16, .65, .006, "Screen", 0); box(0, .015, .03, .1, .08, .03, "Metal"); box(0, 0, 0, .5, .018, .2, "Metal", .006)


def rock(): blob(0, .25, 0, .4, "Tint", .13, 2, 5, .65)
def car():
    low = [(-1.99, .30), (-2.0, .52), (-1.93, .68), (-1.62, .80), (-.92, .90), (1.30, .95), (1.86, .92), (1.98, .78), (2.0, .48), (1.94, .30)]
    body = prism(low, -.88, .88, "Tint", .07, 4)
    cabin = prism([(-1.02, .86), (-.42, 1.32), (-.20, 1.385), (.72, 1.39), (.95, 1.33), (1.62, .90)], -.80, .80, "Tint", .045, 3, .26, .86)
    prism([(-.80, .93), (-.36, 1.27), (-.17, 1.32), (.18, 1.33), (.18, .93)], -.815, .815, "Glass", 0, 1, .26, .86); prism([(.27, .93), (.27, 1.33), (.68, 1.33), (.88, 1.27), (1.32, .93)], -.815, .815, "Glass", 0, 1, .26, .86)
    prism([(-1.02, .885), (-.455, 1.32), (-.40, 1.30), (-.90, .885)], -.68, .68, "Glass", 0, 1, .2, .86); prism([(.99, 1.335), (1.64, .915), (1.50, .915), (.90, 1.32)], -.66, .66, "Glass", 0, 1, .2, .86)
    for z in (-1.24, 1.26):
        for s in (-1, 1): carve(body, s * .86, .34, z, .395, .5); wheel(s * .77, .33, z, .33, .22)
    box(0, .26, 0, 1.5, .12, 3.7, "Dark", .03); box(0, .40, -1.985, 1.05, .15, .05, "Dark", .02); box(0, .31, -1.99, 1.6, .07, .06, "Dark", .02); box(0, .31, 1.985, 1.6, .10, .06, "Dark", .02); box(0, .66, -1.955, .42, .02, .04, "Chrome", .004)
    for s in (-1, 1):
        box(s * .64, .60, -1.915, .36, .10, .10, "Glow", .03); box(s * .66, .70, 1.93, .34, .10, .10, "Tail", .03); box(s * .885, .80, -.72, .07, .10, .16, "Tint", .03)
        for z in (-.12, .86): box(s * .884, .78, z, .02, .025, .16, "Chrome", .006)
        box(s * .882, .33, 0, .03, .07, 1.75, "Dark", .012)
    box(0, .52, 1.995, .46, .11, .02, "Paper", .004); box(0, .52, -2.005, .42, .09, .02, "Paper", .004)
def cube(): box(0, 0, 0, .6, .6, .6, bevel=.025)
def sphere(): ball(0, .3, 0, .3, .3, .3, n=48)
def cylinder(): cyl(0, 0, 0, .25, .8, bevel=.015, n=56)
def cone(): cyl(0, 0, 0, .3, .8, r2=0.004, n=56)

def fridge():
    box(0, .04, .03, .8, 1.76, .62, bevel=.03); box(0, 0, .03, .7, .05, .5, "Dark", 0)
    box(0, .62, -.31, .79, 1.17, .06, bevel=.02); box(0, .06, -.31, .79, .54, .06, bevel=.02)
    for y, h in ((.75, .6), (.3, .24)): box(-.32, y, -.35, .03, h, .03, "Metal", .008)
def stove():
    box(0, 0, 0, .7, .88, .62, bevel=.015); box(0, .88, 0, .7, .02, .62, "Dark", .005); box(0, .2, -.315, .56, .42, .02, "Glass", .01); box(0, .66, -.33, .5, .025, .025, "Metal", .008)
    for s in (-1, 1):
        for z in (-.14, .14): cyl(s * .17, .893, z, .09, .007, "Metal")
        for x in (.12, .26): lying(s * x, .78, -.32, .025, .03, "Dark", 'Z', 16)
def bathtub():
    box(0, .08, 0, 1.7, .52, .8, bevel=.12); box(0, .575, 0, 1.46, .03, .58, "Glass", .01); cyl(.7, .58, 0, .02, .16, "Metal"); lying(.63, .73, 0, .018, .16, "Metal")
    for s in (-1, 1):
        for z in (-.28, .28): cyl(s * .65, 0, z, .03, .12, "Metal")
def toilet():
    cyl(0, 0, -.02, .12, .3, r2=.15); lathe([(.1, .25), (.18, .36), (.2, .42), (.15, .42), (.1, .3), (0, .3)], z=-.12); box(0, .3, .2, .3, .12, .3, bevel=.02); box(0, .4, .26, .4, .38, .16, bevel=.025); box(0, .78, .26, .42, .03, .18, bevel=.01)
def sink():
    cyl(0, 0, .06, .1, .75, r2=.08); box(0, .72, 0, .6, .15, .5, bevel=.05); box(0, .865, -.03, .44, .01, .32, "Glass", .004); cyl(0, .86, .18, .016, .14, "Metal"); lying(0, .99, .12, .014, .14, "Metal", 'Z')
def streetlight():
    cyl(0, 0, 0, .19, .10, bevel=.02); cyl(0, .10, 0, .13, .30, r2=.075, bevel=.012); cyl(0, .38, 0, .055, 2.45, r2=.04); cyl(0, .40, 0, .085, .04, bevel=.012); cyl(0, 2.72, 0, .075, .05, bevel=.015)
    lathe([(0, 2.80), (.09, 2.82), (.13, 2.88), (.12, 2.90)]); cyl(0, 2.90, 0, .115, .32, "Glow", .17, n=24); lathe([(.25, 3.20), (.24, 3.24), (.12, 3.36), (.05, 3.42), (.03, 3.5), (0, 3.5)]); lathe([(0, 3.19), (.25, 3.20)])
    for i in range(6): a = i * math.pi / 3; bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=.008, depth=.34, location=P(.15 * math.cos(a), 3.05, .15 * math.sin(a)), rotation=(-.17 * math.sin(a), -.17 * math.cos(a), 0)); finish(bpy.context.object, "Tint")
def gable(w, h0, h1, d, m):
    me = bpy.data.meshes.new("g"); x, z = w / 2, d / 2
    me.from_pydata([P(*p) for p in [(-x, h0, -z), (x, h0, -z), (0, h1, -z), (-x, h0, z), (x, h0, z), (0, h1, z)]], [], [(0, 1, 2), (3, 5, 4), (0, 2, 5, 3), (1, 4, 5, 2), (0, 3, 4, 1)]); me.update()
    o = bpy.data.objects.new("g", me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    return finish(o, m, smooth=False)
def window(x, y, z, w, h, axis, s, sill=True, round=.008):
    """A framed window on the wall facing axis ('x' or 'z') in direction s; z is the wall's distance from the middle."""
    def b(u, v, du, dv, out, dep, m, bev=None):
        bev = round if bev is None else min(bev, round)
        if axis == 'z': box(u, v, s * (z + out), du, dv, dep, m, bev)
        else: box(s * (z + out), v, u, dep, dv, du, m, bev)
    b(x, y, w, h, -.03, .08, "Window", 0)
    for k in (-1, 1): b(x + k * (w / 2 + .02), y - .04, .08, h + .08, .02, .12, "Light")
    b(x, y + h, w + .12, .08, .02, .12, "Light"); b(x, y - .06, w + (.22 if sill else .12), .07, .05 if sill else .02, .2 if sill else .12, "Stone"); b(x, y, .035, h, .012, .05, "Light", .004); b(x, y + h * .55, w, .035, .012, .05, "Light", .004)
def house():
    box(0, 0, 0, 4.4, 2.6, 4.4, bevel=.01); box(0, 0, 0, 4.5, .22, 4.5, "Stone", .02); gable(4.4, 2.58, 4.2, 4.3, "Tint")
    for s in (-1, 1): prism([(-2.5, 0), (2.5, 0), (2.5, .1), (-2.5, .1)], 0, 3.17, "Roof", .01, 1); o = parts[-1]; bpy.context.view_layer.objects.active = o; o.rotation_euler = (0, -math.atan2(1.95, 2.5), 0 if s > 0 else math.pi); o.location = P(0, 4.42, 0); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True)
    box(1.2, 2.9, .6, .55, 1.5, .55, "Clay", .02); box(1.2, 4.36, .6, .66, .12, .66, "Stone", .02)
    box(0, 0, -2.23, 1.0, 2.05, .08, "Door", .02); box(0, 1.35, -2.275, .6, .42, .02, "Window", 0); ball(.36, .98, -2.30, .04, .04, .04, "Chrome")
    for k in (-1, 1): box(k * .55, 0, -2.24, .1, 2.12, .12, "Light", .01); cyl(k * .85, .15, -2.44, .045, 2.1, "Light")
    box(0, 2.08, -2.24, 1.24, .1, .12, "Light", .01); box(0, 0, -2.36, 2, .16, .28, "Stone", .02); box(0, 2.24, -2.35, 2, .1, .3, "Roof", .02)
    for k in (-1, 1): window(k * 1.55, .95, 2.2, .9, 1.05, 'z', -1); window(k * 1.1, .95, 2.2, 1.0, 1.05, 'z', 1); window(-1.0, .95, 2.2, 1.0, 1.05, 'x', k); window(1.0, .95, 2.2, 1.0, 1.05, 'x', k)
    window(0, 2.85, 2.15, .7, .65, 'z', -1)
def building_floor():
    box(0, 0, 0, 5.72, 2.8, 5.72, bevel=0); box(0, 0, 0, 6, .22, 6, "Stone", 0)
    for a in 'xz':
        for s in (-1, 1):
            for x in (-2.25, -.75, .75, 2.25): window(x, .82, 2.86, .95, 1.5, a, s, round=0)
    for sx in (-1, 1):
        for sz in (-1, 1): box(sx * 2.8, .2, sz * 2.8, .24, 2.6, .24, "Stone", 0)
def building_ground():
    box(0, 0, 0, 5.72, 3.4, 5.72, bevel=0); box(0, 0, 0, 6, .3, 6, "Stone", 0); box(0, 3.1, 0, 5.98, .3, 5.98, "Stone", 0)
    for s in (-1, 1): window(s * 1.95, .55, 2.86, 1.7, 1.95, 'z', -1, round=0); box(s * 1.95, 2.62, -2.93, 1.9, .28, .14, "Dark", .02)
    box(0, .02, -2.87, 1.6, 2.5, .1, "Light", .02); box(-.37, .06, -2.915, .66, 2.3, .05, "Window", 0); box(.37, .06, -2.915, .66, 2.3, .05, "Window", 0); cyl(-.07, .9, -2.96, .014, .5, "Chrome"); cyl(.07, .9, -2.96, .014, .5, "Chrome"); box(0, 2.66, -2.92, 1.3, .22, .1, "Glow", .02)
    for x in (-2.25, -.75, .75, 2.25):
        window(x, .9, 2.86, .95, 1.7, 'z', 1, round=0)
        for s in (-1, 1): window(x, .9, 2.86, .95, 1.7, 'x', s, round=0)
    for sx in (-1, 1):
        for sz in (-1, 1): box(sx * 2.8, .25, sz * 2.8, .28, 3, .28, "Stone", 0)
def building_roof():
    box(0, 0, 0, 5.9, .25, 5.9, "Stone", .03)
    for s in (-1, 1): box(0, 0, s * 2.9, 6, .8, .2, "Stone", .03); box(s * 2.9, 0, 0, .2, .8, 6, "Stone", .03)
    box(1.2, .25, 1.0, 1.4, .5, 1.1, "Metal", .03); lying(1.2, .5, .44, .2, .02, "Dark", 'Z'); box(-1.4, .25, -.8, 1.0, .42, .9, "Light", .03); cyl(-1.2, .25, 1.4, .5, .5, "Clay", bevel=.03); cyl(.4, .25, -1.6, .12, .5, "Metal"); box(1.7, .25, -1.5, .9, .3, .9, "Glass", .02)
def street():
    box(0, 0, 0, 12, .012, 6, "Asphalt", 0)
    for s in (-1, 1): box(0, 0, s * 2.78, 12, .04, .44, "Asphalt", .0); box(0, 0, s * 2.53, 12, .04, .07, "Stone", .008)
def crossroad():
    box(0, 0, 0, 6, .012, 6, "Asphalt", 0)
    for x in (-1, 1):
        for z in (-1, 1): box(x * 2.76, 0, z * 2.76, .48, .04, .48, "Asphalt", 0); box(x * 2.53, 0, z * 2.76, .05, .042, .48, "Stone", .006); box(x * 2.76, 0, z * 2.53, .48, .042, .05, "Stone", .006)
def traffic_light():
    cyl(0, 0, .06, .13, .14, bevel=.02); cyl(0, .1, .06, .05, 3.0, bevel=.01); box(0, 2.16, -.05, .32, .96, .16, "Dark", .03); box(0, 2.10, .04, .4, 1.08, .02, "Dark", .01)
    for y, m in ((2.96, "Red"), (2.64, "Amber"), (2.32, "Green")):
        lying(0, y, -.135, .105, .02, m, 'Z', bevel=.006)
        bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=.12, depth=.13, end_fill_type='NOTHING', location=P(0, y, -.185), rotation=(math.pi / 2, 0, 0)); o = bpy.context.object
        t = o.modifiers.new("t", 'SOLIDIFY'); t.thickness = .008; bpy.ops.object.modifier_apply(modifier="t"); finish(o, "Dark")
    box(0, 1.1, 0, .12, .22, .08, "Amber", .02); cyl(0, 3.1, .06, .06, .1, r2=.02)
def bus():
    body = box(0, .36, 0, 2.4, 2.5, 8, bevel=.16); box(0, 2.84, .4, 1.7, .08, 3, "Light", .03)
    box(0, 1.42, .25, 2.424, .92, 6.9, "Glass", .02); box(0, 1.15, -3.99, 2.12, 1.32, .05, "Glass", .02); box(0, 1.5, 3.99, 1.8, .8, .05, "Glass", .02); box(0, 2.52, -4.0, 1.7, .24, .05, "Screen", .01)
    for z in (-2.95, -1.65, -.35, .95, 2.25, 3.4): box(0, 1.40, z, 2.45, .96, .09, "Dark", .005)
    box(0, .95, 0, 2.43, .07, 7.6, "Dark", .01); box(0, .84, 0, 2.43, .05, 7.6, "Dark", .01)
    for z in (-2.5, 2.35):
        for s in (-1, 1): carve(body, s * 1.15, .5, z, .58, .7); wheel(s * 1.03, .48, z, .48, .3)
    for s in (-1, 1): box(s * .92, .62, -3.99, .34, .2, .06, "Glow", .03); box(s * .95, .8, 3.99, .28, .34, .06, "Tail", .02); box(s * 1.12, 1.9, -4.0, .12, .42, .14, "Dark", .03)
    box(0, .34, -3.97, 2.3, .2, .12, "Dark", .03); box(0, .34, 3.97, 2.3, .2, .12, "Dark", .03); box(1.212, .5, -3.2, .02, 2.0, .9, "Glass", .005)
def truck():
    box(0, .5, .2, 1.0, .2, 5.0, "Dark", .02); box(0, .78, .95, 2.2, 1.92, 3.6, "Light", .04)
    for z in (-.8, -.1, .6, 1.3, 2.0, 2.7): box(0, .8, z, 2.21, 1.88, .035, "Metal", .004)
    cab = prism([(-2.8, .45), (-2.8, 1.12), (-2.62, 1.32), (-2.36, 2.12), (-2.2, 2.22), (-1.0, 2.24), (-1.0, .45)], -1.02, 1.02, "Tint", .06, 4)
    prism([(-2.655, 1.34), (-2.41, 2.08), (-2.34, 2.05), (-2.55, 1.34)], -.9, .9, "Glass"); prism([(-2.42, 1.32), (-2.2, 2.02), (-1.5, 2.04), (-1.5, 1.32)], -1.03, 1.03, "Glass")
    carve(cab, 0, .46, -2.0, .53, 3)
    for z in (-2.0, 1.75):
        for s in (-1, 1): wheel(s * .92, .44, z, .44, .3)
    for s in (-1, 1): box(s * .78, .72, -2.79, .32, .18, .06, "Glow", .03); box(s * .9, .62, 2.74, .24, .16, .05, "Tail", .02); box(s * 1.06, 1.45, -2.4, .1, .36, .1, "Dark", .03)
    box(0, .66, -2.8, 1.1, .36, .05, "Dark", .02); box(0, .38, -2.78, 2.05, .2, .14, "Chrome", .04)
def sign():
    cyl(0, 0, .01, .03, 2.2, "Metal"); cyl(0, 0, .01, .09, .03, "Metal")
    for r, z, m in ((.35, -.018, "Light"), (.325, -.026, "Tint")):
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=r / math.cos(math.pi / 8), depth=.014, location=P(0, 1.95, z), rotation=(math.pi / 2, 0, 0)); o = bpy.context.object; o.rotation_euler[1] = math.pi / 8; finish(o, m, smooth=False)
    bpy.ops.object.text_add(location=P(0, 1.95, -.036), rotation=(math.pi / 2, 0, math.pi)); o = bpy.context.object; o.data.body = "STOP"; o.data.align_x = 'CENTER'; o.data.align_y = 'CENTER'; o.data.size = .235; o.data.extrude = .003; bpy.ops.object.convert(target='MESH'); finish(bpy.context.object, "Light", smooth=False)
def hydrant():
    cyl(0, 0, 0, .15, .06, bevel=.012); cyl(0, .05, 0, .10, .5, bevel=.01); cyl(0, .5, 0, .13, .05, bevel=.012); lathe([(.115, .55), (.10, .63), (.05, .69), (0, .70)]); cyl(0, .69, 0, .03, .11, n=6); lying(0, .42, 0, .05, .35, "Tint", bevel=.01); lying(0, .36, -.10, .065, .13, "Tint", 'Z', bevel=.01); lying(0, .36, -.17, .04, .03, "Chrome", 'Z', 6)
def fountain():
    lathe([(1.12, .06), (1.15, .42), (1.17, .5), (1.28, .5), (1.3, .46), (1.24, .38), (1.22, .1), (1.3, .04), (1.3, 0), (0, 0)], n=56); lathe([(0, .08), (1.14, .08)], "Dark")
    lathe([(.28, .06), (.2, .2), (.12, .4), (.13, .75), (.22, .92), (.5, 1.06), (.58, 1.17), (.54, 1.18), (.46, 1.09), (.12, 1.02), (0, 1.02)], n=48); lathe([(.13, 1.0), (.06, 1.15), (.055, 1.4), (.16, 1.5), (.18, 1.56), (.14, 1.55), (.05, 1.52), (.04, 1.7), (0, 1.8)], n=32)
def fence():
    for i in range(9):
        x = -.92 + i * .23; prism([(-.015, 0), (.015, 0), (.015, .97), (-.015, .97)], x - .065, x + .065, bevel=.006)
        box(x, .95, 0, .06, .05, .028, bevel=.006)
    for y in (.25, .7): box(0, y, .035, 2, .08, .03, bevel=.008)
def tent():
    gable(2.4, 0, 1.6, 2.4, "Tint"); me = gable(.9, .01, 1.15, 2.42, "Dark"); cyl(0, 0, -1.2, .02, 1.6, "Wood")
def campfire():
    for i in range(11): a = i * 2 * math.pi / 11; blob(.37 * math.cos(a), .06, .37 * math.sin(a), .095, "Stone", .16, 2, i, .8)
    cyl(0, 0, 0, .3, .03, "Dark"); cyl(0, .02, 0, .16, .05, "Glow", .02, n=11)
    for i in range(6):
        a = i * math.pi / 3; bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=.035, depth=.55, location=P(.09 * math.cos(a), .24, .09 * math.sin(a)), rotation=(.62 * math.sin(a), -.62 * math.cos(a), 0)); finish(bpy.context.object, "Trunk")
def snowman():
    ball(0, .42, 0, .45, .42, .45); ball(0, .98, 0, .32, .31, .32); ball(0, 1.38, 0, .21, .2, .21); cyl(0, 1.52, 0, .24, .02, "Dark"); cyl(0, 1.53, 0, .16, .19, "Dark")
    for s in (-1, 1): ball(s * .07, 1.43, -.185, .022, .022, .022, "Dark")
    lying(0, 1.38, -.24, .02, .14, "Clay", 'Z', 10); cyl(0, 1.16, 0, .22, .06, "Clay", bevel=.02)
    for y in (.9, 1.02): ball(0, y, -.315, .025, .025, .025, "Dark")
def person():
    for s in (-1, 1): box(s * .09, .06, 0, .14, .78, .16, "Dark", .05); box(s * .09, 0, -.03, .14, .08, .28, "Trunk", .03); cyl(s * .225, .78, 0, .045, .62, "Tint", bevel=.02); ball(s * .225, .76, 0, .05, .06, .05, "Skin")
    box(0, .8, 0, .37, .62, .21, bevel=.07); cyl(0, 1.4, 0, .05, .09, "Skin"); ball(0, 1.58, 0, .115, .14, .125, "Skin"); ball(0, 1.635, .02, .123, .115, .125, "Trunk")
def animal(w, h, d, head, ear, tail):
    leg = h * .42
    for s in (-1, 1):
        for z in (-d * .2, d * .24): cyl(s * w * .28, 0, z, w * .13, leg + .06)
    ball(0, leg + h * .14, d * .02, w * .42, h * .2, d * .34); ball(0, h * .74, -d * .33, head, head, head * 1.05); ball(0, h * .68, -d * .33 - head * .9, head * .5, head * .4, head * .55, "Light"); ball(0, h * .72, -d * .33 - head * 1.42, head * .16, head * .13, head * .12, "Dark")
    for s in (-1, 1): ball(s * head * .42, h * .79, -d * .33 - head * .85, head * .12, head * .14, head * .1, "Dark"); cyl(s * head * .62, h * .74 + head * .55, -d * .32, head * .34, ear, r2=.002, n=10)
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=w * .07, depth=tail, location=P(0, h * .72, d * .4), rotation=(math.radians(-25), 0, 0)); finish(bpy.context.object, "Tint")
def dog(): animal(.35, .6, .9, .12, .1, .3)
def cat(): animal(.2, .35, .5, .075, .07, .22)
def bottle(): lathe([(0, 0), (.043, 0), (.045, .01), (.045, .17), (.016, .225), (.016, .285), (0, .285)]); cyl(0, .275, 0, .018, .025, "Metal"); cyl(0, .05, 0, .0455, .08, "Paper")
def plate(): lathe([(0, 0), (.07, 0), (.08, .008), (.13, .03), (.125, .03), (.078, .013), (0, .011)])
def candle(): cyl(0, 0, 0, .04, .012, "Metal"); cyl(0, .01, 0, .025, .13, bevel=.004); cyl(0, .14, 0, .002, .015, "Dark"); ball(0, .175, 0, .009, .025, .009, "Glow")
def pillow(): ball(0, .075, 0, .25, .075, .175); box(0, .03, 0, .43, .09, .29, bevel=.045)
def mirror():
    box(0, .1, 0, .6, 1.6, .04, bevel=.015); box(0, .15, -.022, .5, 1.5, .01, "Mirror", 0)
    for s in (-1, 1): box(s * .22, 0, 0, .05, .12, .3, "Wood", .01)
def bin(): lathe([(0, 0), (.14, 0), (.185, .52), (.17, .52), (.13, .02), (0, .02)]); cyl(0, .52, 0, .2, .03); lathe([(.19, .55), (.13, .59), (0, .6)])

traffic = {"traffic light": traffic_light}
SIZE = {"traffic light": (.4, 3.2, .4), **dict(building_ground=(6, 3.4, 6), building_floor=(6, 2.8, 6), building_roof=(6, .8, 6), street=(12, .04, 6), crossroad=(6, .04, 6), bus=(2.4, 2.9, 8), truck=(2.2, 2.7, 5.6), sign=(.7, 2.3, .1), hydrant=(.35, .8, .35), fountain=(2.6, 1.8, 2.6),
    fridge=(.8, 1.8, .7), stove=(.7, .9, .65), bathtub=(1.7, .6, .8), toilet=(.4, .8, .65), sink=(.6, .9, .5), streetlight=(.5, 3.5, .5), house=(5, 4.5, 5), fence=(2, 1, .1), tent=(2.4, 1.6, 2.4), campfire=(.9, .6, .9),
    snowman=(.9, 1.7, .9), person=(.5, 1.75, .35), dog=(.35, .6, .9), cat=(.2, .35, .5), bottle=(.09, .3, .09), plate=(.26, .03, .26), candle=(.08, .2, .08), pillow=(.5, .15, .35), mirror=(.6, 1.7, .3), bin=(.4, .6, .4),
    table=(1.6, .75, .9), desk=(1.4, .75, .7), bench=(1.5, .45, .45), chair=(.5, .95, .5), sofa=(2, .85, .9), bed=(1.6, .95, 2.1), shelf=(1, 1.8, .35), cabinet=(1, .9, .5), rug=(3, .02, 2),
    lamp=(.3, .5, .3), plant=(.4, .7, .4), vase=(.2, .35, .2), book=(.24, .05, .17), cup=(.12, .12, .09), laptop=(.35, .25, .27), tv=(1.2, .75, .2), tree=(2.2, 4, 2.2), bush=(.9, .7, .9), rock=(.8, .5, .7),
    car=(1.8, 1.4, 4), cube=(.6, .6, .6), sphere=(.6, .6, .6), cylinder=(.5, .8, .5), cone=(.6, .8, .6))}
for grown in ("tree", "bush"): SIZE.pop(grown)   # these are grown by Nature.cs

exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "models_extra.py"), encoding="utf8").read(), "models_extra.py", "exec"))
exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "models_wide.py"), encoding="utf8").read(), "models_wide.py", "exec"))

ONLY = sys.argv[sys.argv.index("--") + 2:]   # optional: names of the models to rebuild
for name, size in SIZE.items():
    if ONLY and name not in ONLY: continue
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(); parts.clear()
    (traffic.get(name) or NAMED.get(name) or globals()[name.replace(' ', '_')])()
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1: bpy.ops.object.join()
    o = bpy.context.object; o.name = o.data.name = name
    size = size or tuple(max(v.co[i] for v in o.data.vertices) - min(v.co[i] for v in o.data.vertices) for i in (0, 2, 1)); own = SIZE[name] is None
    lo = [min(v.co[i] for v in o.data.vertices) for i in range(3)]; hi = [max(v.co[i] for v in o.data.vertices) for i in range(3)]
    want = (size[0], size[2], size[1]); ratio = [want[i] / (hi[i] - lo[i]) for i in range(3)]
    # Fit the mesh exactly to the box the solver uses, so what you see is what is collision-tested.
    for v in o.data.vertices if not own else ():
        v.co = Vector(((v.co.x - (lo[0] + hi[0]) / 2) * ratio[0], (v.co.y - (lo[1] + hi[1]) / 2) * ratio[1], (v.co.z - lo[2]) * ratio[2]))
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
    print("MODEL", name, "tris", sum(len(p.vertices) - 2 for p in o.data.polygons), "fit", " ".join(f"{r:.2f}" for r in ratio))
