"""The second set of SceneSpeak models. Loaded by build_models.py, which provides the helpers (box, cyl, ball, lathe, ...).
Same conventions: X right, Y up, the front faces -Z, sizes in metres, "Tint" takes the object's colour in the app.
"""
SHADES.update({"Gold": (.83, .65, .17), "Hay": (.85, .71, .35), "Soil": (.25, .17, .11), "Petal": (.85, .25, .38), "PetalB": (.95, .78, .25), "Food": (.78, .53, .28), "Sand": (.85, .74, .54),
               "Siren": (.8, .05, .05), "SirenBlue": (.05, .15, .8), "Berry": (.75, .12, .1), "Brick": (.6, .36, .27), "Paving": (.72, .70, .65)})

# ---- more helpers ----

def tube(x1, y1, z1, x2, y2, z2, r, m="Tint", n=14, r2=None):
    """A round bar between two points."""
    a, b = Vector(P(x1, y1, z1)), Vector(P(x2, y2, z2)); d = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r, radius2=r if r2 is None else r2, depth=d.length, location=(a + b) / 2, rotation=d.to_track_quat('Z', 'Y').to_euler())
    return finish(bpy.context.object, m)

def ring(x, y, z, big, small, m="Tint", axis='X', n=36):
    rot = {'X': (0, math.pi / 2, 0), 'Y': (0, 0, 0), 'Z': (math.pi / 2, 0, 0)}[axis]
    bpy.ops.mesh.primitive_torus_add(major_radius=big, minor_radius=small, location=P(x, y, z), rotation=rot, major_segments=n, minor_segments=8)
    return finish(bpy.context.object, m)

def prismz(profile, z0, z1, m="Tint", bevel=0):
    """Extrudes a front view, given as (x, y) points, along z."""
    n = len(profile); vs = [P(x, y, z) for z in (z0, z1) for x, y in profile]
    me = bpy.data.meshes.new("p"); me.from_pydata(vs, [], [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]); me.update()
    o = bpy.data.objects.new("p", me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    return finish(o, m, bevel, smooth=False)

def pitched(w, y0, h, d, over=.3, t=.14, m="Roof"):
    """A gable roof whose ridge runs along z, open at the ends so the wall shows."""
    k = h / (w / 2); x = w / 2 + over; prismz([(-x, y0 - over * k), (0, y0 + h), (x, y0 - over * k), (x, y0 - over * k + t), (0, y0 + h + t * 1.3), (-x, y0 - over * k + t)], -d / 2 - over, d / 2 + over, m)

def slanted(x, y, z, w, h, d, m, tilt, bevel=.01):
    """A box turned about the x axis; positive tilts the top backwards."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=P(x, y, z), rotation=(-tilt, 0, 0)); o = bpy.context.object; o.scale = (w, d, h); return finish(o, m, min(bevel, w * .45, h * .45, d * .45), 3)

def words(text, x, y, z, size, m="Light", depth=.012):
    bpy.ops.object.text_add(location=P(x, y, z), rotation=(math.pi / 2, 0, math.pi)); o = bpy.context.object; o.data.body = text; o.data.align_x = 'CENTER'; o.data.align_y = 'CENTER'; o.data.size = size; o.data.extrude = depth; bpy.ops.object.convert(target='MESH'); finish(bpy.context.object, m, smooth=False)

def beacon(y, z, w=1.0):
    box(0, y, z, w, .05, .22, "Dark", .02)
    box(-w * .27, y + .04, z, w * .4, .1, .18, "Siren", .03); box(w * .27, y + .04, z, w * .4, .1, .18, "SirenBlue", .03)

# ---- paths, streets and signs ----

def walkway():
    for ix in range(2):
        for iz in range(2): box(-.25 + ix * .5, 0, -.325 + iz * .65, .47, .03, .62, "Tint", .012)
    for s in (-1, 1): box(0, 0, s * .745, 1, .034, .1, "Stone", .008)
    box(0, 0, 0, 1, .012, 1.4, "Soil", 0)
def crosswalk():
    for i in range(6): box(0, 0, -2.2 + i * .88, 2.2, .012, .5, "Light", .002)
def mailbox():
    box(0, 0, 0, .08, .8, .08, "Wood", .01); box(0, .8, 0, .2, .02, .42, "Wood", .005)
    prismz([(-.1, .82), (.1, .82), (.1, .96)] + [(.1 * math.cos(a * math.pi / 10), .96 + .1 * math.sin(a * math.pi / 10)) for a in range(1, 10)] + [(-.1, .96)], -.22, .22); box(0, .84, -.225, .15, .17, .01, "Metal", .01); box(.115, .92, .05, .015, .16, .03, "Berry", .004); box(.115, 1.05, .0, .015, .06, .12, "Berry", .004)
def bus_stop():
    for x in (-1.42, 1.42):
        for z in (-.55, .6): cyl(x, 0, z, .04, 2.35, "Metal")
        box(x, .35, .03, .02, 1.7, 1.05, "Glass", .004)
    box(0, .35, .62, 2.8, 1.7, .02, "Glass", .004); box(0, 2.35, 0, 3, .1, 1.4, "Tint", .04); box(0, .42, .38, 1.9, .05, .34, "Wood", .015)
    for x in (-.8, .8): box(x, 0, .38, .05, .42, .28, "Metal", .008)
    box(-.75, .75, .6, .8, 1.15, .05, "Paper", .01); box(0, 2.38, -.71, 1.3, .16, .03, "Light", .008); words("BUS", 0, 2.46, -.735, .13, "Dark", .004)
def billboard():
    for x in (-1.6, 1.6): cyl(x, 0, .12, .11, 2.5, "Metal")
    box(0, 2.3, 0, 5, 2.6, .14, "Dark", .02); box(0, 2.4, -.08, 4.8, 2.4, .03, "Tint", .005); words("SCENE", 0, 3.95, -.1, .95); words("SPEAK", 0, 3.05, -.1, .95); box(0, 2.18, -.26, 4.8, .05, .4, "Metal", .01)
    for x in (-1.6, 0, 1.6): tube(x, 2.25, -.3, x, 2.42, -.42, .03, "Metal"); box(x, 2.4, -.42, .3, .07, .1, "Glow", .02)
def barrier():
    for x in (-.6, .6): slanted(x, .48, -.13, .06, 1.0, .05, "Metal", math.radians(-14)); slanted(x, .48, .13, .06, 1.0, .05, "Metal", math.radians(14))
    for y in (.38, .74):
        box(0, y, -.17 + (y - .38) * .25, 1.6, .2, .03, "Light", .006)
        for i in range(5): box(-.64 + i * .32, y + .003, -.176 + (y - .38) * .25, .16, .194, .03, "Tint", .003)
    for x in (-.6, .6): ball(x, 1.03, 0, .06, .07, .06, "Amber", 16)
def flagpole():
    cyl(-.6, 0, 0, .18, .12, "Stone", bevel=.03); cyl(-.6, .1, 0, .05, 5.75, "Metal", .03); ball(-.6, 5.9, 0, .07, .07, .07, "Gold", 16)
    n = 14; w, h = 1.45, .95; vs = [P(-.56 + w * i / n, y, .09 * math.sin(i * .9)) for i in range(n + 1) for y in (4.8, 4.8 + h)]
    me = bpy.data.meshes.new("f"); me.from_pydata(vs, [], [(i * 2, i * 2 + 1, i * 2 + 3, i * 2 + 2) for i in range(n)]); o = bpy.data.objects.new("f", me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); s = o.modifiers.new("s", 'SOLIDIFY'); s.thickness = .02; bpy.ops.object.modifier_apply(modifier="s"); finish(o, "Tint")
def phone_booth():
    box(0, 0, 0, .9, .1, .9, bevel=.01); box(0, 2.15, 0, .9, .2, .9, bevel=.03); box(0, 2.32, 0, .76, .08, .76, bevel=.03)
    for sx in (-1, 1):
        for sz in (-1, 1): box(sx * .41, .1, sz * .41, .08, 2.06, .08, bevel=.01)
    for s in (-1, 1):
        box(s * .42, .1, 0, .02, 2.06, .8, "Glass", 0); box(0, .1, s * .42, .8, 2.06, .02, "Glass", 0)
        for k in range(6): box(s * .43, .4 + k * .33, 0, .03, .03, .78, bevel=.004); box(0, .4 + k * .33, s * .43, .78, .03, .03, bevel=.004)
        for q in (-.14, .14): box(q, .1, s * .43, .025, 2.05, .03, bevel=.004); box(s * .43, .1, q, .03, 2.05, .025, bevel=.004)
        box(0, 2.18, s * .452, .7, .12, .01, "Paper", .003)
    words("TELEPHONE", 0, 2.24, -.462, .1, "Dark", .003); box(0, 1.1, .3, .3, .5, .15, "Dark", .02)
def parking_meter():
    cyl(0, 0, 0, .09, .03, "Metal"); cyl(0, 0, 0, .03, .95, "Metal"); box(0, .92, 0, .19, .24, .13, bevel=.03); lying(0, 1.17, 0, .095, .13, "Tint", 'Z', bevel=.01); lying(0, 1.17, -.066, .07, .01, "Glass", 'Z'); box(0, .98, -.07, .1, .05, .01, "Chrome", .003)
def dumpster():
    prism([(-.6, .3), (-.45, .1), (.55, .1), (.6, 1.2), (-.6, 1.0)], -.95, .95, bevel=.02); slanted(0, 1.16, 0, 1.96, .06, 1.24, "Dark", 0); bpy.context.object.rotation_euler[0] = 0
    for s in (-1, 1): box(s * .97, .7, 0, .08, .12, .8, bevel=.02); [lying(s * .8, .08, z, .08, .06, "Rubber") for z in (-.4, .4)]
    for i in range(5): box(-.76 + i * .38, .3, -.61, .05, .7, .04, bevel=.01)
def vending_machine():
    box(0, .06, 0, 1, 1.84, .78, bevel=.03); box(0, 0, 0, .9, .08, .7, "Dark"); box(-.13, .55, -.385, .66, 1.2, .03, "Glass", .01); box(.36, .8, -.39, .16, .6, .02, "Dark", .01); box(0, .22, -.39, .7, .2, .03, "Dark", .02); box(0, 1.76, -.385, .9, .12, .03, "Glow", .01)
    r = random.Random(4)
    for row in range(5):
        for c in range(6): cyl(-.4 + c * .108, .6 + row * .23, -.41, .034, .14, r.choice(["Berry", "PetalB", "Leaf", "SirenBlue", "Light"]), n=12)
    for k in range(4): box(.36, 1.2 - k * .08, -.405, .1, .04, .01, "Light", .003)

# ---- garden, park and playground ----

def flower_bed():
    for s in (-1, 1): box(0, 0, s * .36, 2, .2, .08, "Wood", .012); box(s * .96, 0, 0, .08, .2, .8, "Wood", .012)
    box(0, 0, 0, 1.9, .16, .7, "Soil", .01); r = random.Random(8)
    for i in range(34):
        x, z, h = r.uniform(-.86, .86), r.uniform(-.27, .27), r.uniform(.14, .26); cyl(x, .15, z, .006, h, "Leaf", n=5); blob(x, .19, z, .07, "Leaf", .25, 1, i, .6); m = r.choice(["Tint", "Tint", "Petal", "PetalB", "Light"])
        for k in range(5): a = k * 1.2566; ball(x + .035 * math.cos(a), .15 + h, z + .035 * math.sin(a), .026, .012, .026, m, 8)
        ball(x, .158 + h, z, .017, .014, .017, "PetalB", 8)
def picnic_table():
    for i in range(5): box(0, .7, -.32 + i * .16, 1.8, .045, .145, bevel=.01)
    for s in (-1, 1):
        for i in range(2): box(0, .42, s * (.6 + i * .15), 1.8, .045, .135, bevel=.01)
        slanted(s * .62, .36, -.32, .05, .8, .09, "Tint", math.radians(24)); slanted(s * .62, .36, .32, .05, .8, .09, "Tint", math.radians(-24)); box(s * .62, .37, 0, .05, .07, 1.44, bevel=.006); box(s * .62, .64, 0, .05, .06, .74, bevel=.006)
def swing_set():
    for s in (-1, 1):
        for z in (-1, 1): tube(s * 1.45, 0, z * .78, s * 1.3, 2.15, 0, .04)
        tube(s * 1.41, .6, -.56, s * 1.41, .6, .56, .025)
    tube(-1.5, 2.15, 0, 1.5, 2.15, 0, .045)
    for x in (-.62, .62):
        for d in (-.2, .2): tube(x + d, 2.12, 0, x + d, .5, 0, .008, "Metal", 6)
        box(x, .46, 0, .46, .04, .2, "Wood", .01)
def slide():
    for s in (-1, 1):
        tube(s * .3, 0, 1.42, s * .3, 1.95, 1.0, .03, "Metal"); tube(s * .3, 0, .6, s * .3, 1.3, .8, .03, "Metal"); tube(s * .3, 1.95, 1.0, s * .3, 1.75, .55, .025, "Metal")
    for k in range(6): tube(-.3, .2 + k * .2, 1.38 - k * .043, .3, .2 + k * .2, 1.38 - k * .043, .02, "Metal", 8)
    box(0, 1.25, .85, .62, .05, .5, "Metal", .01); pts = [(.62, 1.28), (.35, 1.2), (-.95, .3), (-1.4, .22)]
    for (z1, y1), (z2, y2) in zip(pts, pts[1:]):
        prism([(z1, y1), (z2, y2), (z2, y2 + .035), (z1, y1 + .035)], -.27, .27)
        for s in (-1, 1): prism([(z1, y1), (z2, y2), (z2, y2 + .17), (z1, y1 + .17)], s * .27 - .015, s * .27 + .015)
    for s in (-1, 1): tube(s * .24, 0, -1.2, s * .24, .24, -1.2, .02, "Metal"); tube(s * .24, 0, -.2, s * .24, .8, -.2, .02, "Metal")
def seesaw():
    prism([(-.25, 0), (.25, 0), (.06, .42), (-.06, .42)], -.12, .12, "Metal", .01); slanted(0, .46, 0, .28, .05, 3, "Tint", math.radians(9))
    for s in (-1, 1): y = .46 + s * .2; tube(-.13, y + .28, s * 1.15, .13, y + .28, s * 1.15, .015, "Metal"); tube(0, y, s * 1.15, 0, y + .28, s * 1.15, .015, "Metal"); box(0, y + .02, s * 1.32, .26, .04, .26, "Dark", .01)
def sandbox():
    for s in (-1, 1): box(0, 0, s * .93, 2, .26, .14, bevel=.02); box(s * .93, 0, 0, .14, .26, 2, bevel=.02)
    box(0, 0, 0, 1.8, .17, 1.8, "Sand", .01); cyl(.3, .16, .2, .28, .16, "Sand", .05); cyl(-.4, .17, -.3, .09, .16, "Berry", .12); tube(.1, .19, -.5, .35, .3, -.55, .02, "SirenBlue")
def trampoline():
    ring(0, .75, 0, 1.42, .05, "Metal", 'Y', 56); cyl(0, .74, 0, 1.18, .02, "Dark", n=56); lathe([(1.18, .75), (1.2, .79), (1.44, .8), (1.46, .75)], n=56)
    for k in range(6): a = k * math.pi / 3; tube(1.4 * math.cos(a), 0, 1.4 * math.sin(a), 1.4 * math.cos(a), .75, 1.4 * math.sin(a), .03, "Metal")
def statue():
    box(0, 0, 0, 1, .16, 1, "Stone", .03); box(0, .16, 0, .8, .75, .8, "Stone", .02); box(0, .9, 0, .92, .1, .92, "Stone", .03); keep = len(parts)
    for s in (-1, 1): tube(s * .1, 1.0, 0, s * .09, 1.75, 0, .075); ball(s * .1, 1.04, -.05, .08, .05, .15)
    lathe([(.0, 1.6), (.19, 1.62), (.17, 1.85), (.22, 2.2), (.1, 2.32), (0, 2.34)]); ball(0, 2.5, 0, .105, .135, .12); tube(-.2, 2.24, 0, -.42, 2.62, -.12, .05); tube(-.42, 2.62, -.12, -.3, 2.95, -.2, .04); tube(.2, 2.24, 0, .33, 1.95, -.06, .05); tube(.33, 1.95, -.06, .15, 1.8, -.2, .04); cyl(-.3, 2.93, -.2, .03, .1, "Tint", .07)
def well():
    lathe([(.52, 0), (.7, 0), (.7, .72), (.74, .74), (.74, .84), (.5, .84), (.5, .3), (0, .3)], "Stone", n=28); cyl(0, .3, 0, .5, .02, "Glass")
    for s in (-1, 1): box(s * .56, .8, 0, .1, 1.1, .1, "Wood", .01)
    tube(-.62, 1.5, 0, .7, 1.5, 0, .05, "Wood"); tube(0, 1.5, 0, 0, 1.1, 0, .012, "Hay", 6); cyl(0, .92, 0, .1, .2, "Wood", .13); prism([(-.72, 1.72), (0, 2.35), (.72, 1.72), (.72, 1.8), (0, 2.44), (-.72, 1.8)], -.78, .78, "Tint")
def windmill():
    lathe([(1.5, 0), (1.5, .3), (1.0, 5.2), (1.08, 5.3), (0, 5.3)], "Tint", n=12); lathe([(1.12, 5.28), (1.0, 5.7), (.6, 6.2), (0, 6.35)], "Roof", n=24); box(0, 0, -1.42, .8, 1.9, .16, "Door", .02); lying(0, 5.55, -1.12, .16, .7, "Wood", 'Z')
    for y, z in ((2.7, -1.27), (4.1, -1.13)): box(0, y, z, .45, .65, .1, "Window", .01)
    for k in range(4):
        a = math.radians(24) + k * math.pi / 2; c, s = math.cos(a), math.sin(a); q = lambda u, v: (u * c - v * s, 5.55 + u * s + v * c)
        x, y = q(2.75, 0); tube(0, 5.55, -1.42, x, y, -1.42, .05, "Wood")
        prismz([q(.5, .05), q(2.7, .05), q(2.7, .6), q(.5, .6)], -1.44, -1.41, "Cloth")
        for i in range(6): (x1, y1), (x2, y2) = q(.5 + i * .44, .03), q(.5 + i * .44, .62); tube(x1, y1, -1.45, x2, y2, -1.45, .018, "Wood", 6)
        for v in (.32, .62): (x1, y1), (x2, y2) = q(.5, v), q(2.7, v); tube(x1, y1, -1.45, x2, y2, -1.45, .018, "Wood", 6)
def wind_turbine():
    cyl(0, 0, 0, .6, .15, "Stone", bevel=.03); cyl(0, .1, 0, .3, 7.8, "Light", .16); box(0, 7.75, .15, .5, .5, 1.3, "Light", .14); ball(0, 8.0, -.58, .24, .24, .3, "Light")
    for k in range(3):
        a = math.pi / 2 + k * 2 * math.pi / 3; c, s = math.cos(a), math.sin(a); q = lambda u, v: (u * c - v * s, 8.0 + u * s + v * c)
        prismz([q(.1, -.1), q(.7, -.2), q(3.4, -.02), q(3.45, .05), q(.7, .16), q(.1, .1)], -.66, -.60, "Light", .01)
def water_tower():
    for k in range(6): a = k * math.pi / 3; tube(1.35 * math.cos(a), 0, 1.35 * math.sin(a), 1.0 * math.cos(a), 5, 1.0 * math.sin(a), .07, "Metal")
    for y, r in ((1.6, 1.25), (3.3, 1.12)): ring(0, y, 0, r, .04, "Metal", 'Y')
    lathe([(0, 4.6), (.7, 4.8), (1.3, 5.2), (1.45, 5.5), (1.45, 6.9), (1.5, 6.95), (.8, 7.6), (.1, 7.95), (0, 8)]); cyl(0, 0, 0, .14, 4.7, "Metal"); ring(0, 5.35, 0, 1.52, .05, "Metal", 'Y', 48)
def bridge():
    n = 14; f = lambda z: .85 * (1 - (z / 3.5) ** 2)
    for i in range(n):
        z1, z2 = -3.5 + i * .5, -3.0 + i * .5; prism([(z1, f(z1)), (z2, f(z2)), (z2, f(z2) + .12), (z1, f(z1) + .12)], -1.25, 1.25, "Tint", .012)
        for s in (-1, 1): prism([(z1, f(z1) + .85), (z2, f(z2) + .85), (z2, f(z2) + .94), (z1, f(z1) + .94)], s * 1.2 - .05, s * 1.2 + .05); prism([(z1, max(0, f(z1) - .22)), (z2, max(0, f(z2) - .22)), (z2, f(z2) + .02), (z1, f(z1) + .02)], s * 1.1 - .08, s * 1.1 + .08, "Wood")
    for i in range(8):
        z = -3.4 + i * .971
        for s in (-1, 1): box(s * 1.2, f(z) + .05, z, .09, .92, .09, bevel=.012)
def palm_tree():
    pts = [(0, 0), (.1, 1.1), (.28, 2.2), (.36, 3.3), (.34, 4.3)]
    for i, ((x1, y1), (x2, y2)) in enumerate(zip(pts, pts[1:])): tube(x1, y1, 0, x2, y2, 0, .17 - i * .025, "Trunk", 10, .15 - i * .025)
    for k in range(11):
        a = k * 2.4; tilt = .25 + .5 * (k % 3) / 2; prev = None; left = []; right = []
        for t in range(9):
            u = t / 8; r = 1.75 * u; y = 4.3 + 1.0 * u * (1 - tilt) - 1.9 * u * u * (.5 + tilt); w = .2 * math.sin(math.pi * min(1, u * .92 + .08)) + .01; cx, cz = .34 + r * math.cos(a), r * math.sin(a)
            left.append(P(cx - w * math.sin(a), y - w * .45, cz + w * math.cos(a))); right.append(P(cx + w * math.sin(a), y - w * .45, cz - w * math.cos(a))); prev = left[-1]; left[-1] = (left[-1], P(cx, y, cz))
        vs = [p for pair, q in zip(left, right) for p in (pair[0], pair[1], q)]; fs = []
        for t in range(8): fs += [(t * 3, t * 3 + 1, t * 3 + 4, t * 3 + 3), (t * 3 + 1, t * 3 + 2, t * 3 + 5, t * 3 + 4)]
        me = bpy.data.meshes.new("frond"); me.from_pydata(vs, [], fs); o = bpy.data.objects.new("frond", me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); s = o.modifiers.new("s", 'SOLIDIFY'); s.thickness = .012; bpy.ops.object.modifier_apply(modifier="s"); finish(o, "Tint", smooth=False)
    for k in range(3): ball(.34 + .16 * math.cos(k * 2.1), 4.18, .16 * math.sin(k * 2.1), .1, .11, .1, "Food", 14)
def conifer(w, h, layers, m, seed):
    cyl(0, 0, 0, w * .055, h * .3, "Trunk", w * .045); r = random.Random(seed)
    for i in range(layers):
        t = i / layers; y = h * (.13 + .8 * t); rad = w / 2 * (1 - t) ** .85 + w * .03; drop = h * .1; n = 22; vs = [P(0, min(h * .995, y + h * .27), 0)]
        for k in range(n): a = k * 2 * math.pi / n + i * .4; q = rad * (1 if k % 2 else .72) * r.uniform(.92, 1.04); vs.append(P(min(w / 2, q) * math.cos(a), y - (drop * .35 if k % 2 else 0), min(w / 2, q) * math.sin(a)))
        vs.append(P(0, y + h * .06, 0)); fs = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)] + [(n + 1, 1 + (k + 1) % n, 1 + k) for k in range(n)]
        me = bpy.data.meshes.new("c"); me.from_pydata(vs, [], fs); me.update(); o = bpy.data.objects.new("c", me); bpy.context.collection.objects.link(o); finish(o, m, smooth=False)
def pine_tree(): conifer(2.4, 5, 8, "Tint", 3)
def christmas_tree():
    conifer(1.6, 2.35, 7, "Tint", 5); cyl(0, 0, 0, .2, .22, "Berry", .24); r = random.Random(2)
    for i in range(46):
        t = r.uniform(.05, .92); a = i * 2.4; rad = .8 * (1 - t) ** .85 * .93 + .02; ball(rad * math.cos(a), 2.35 * (.13 + .8 * t) - .02, rad * math.sin(a), *((.035,) * 3 if i % 2 else (.045,) * 3), "Glow" if i % 2 else r.choice(["Berry", "Gold", "SirenBlue"]), 10)
    for k in range(5): a = math.pi / 2 + k * 1.2566; c, s = math.cos(a), math.sin(a); tube(0, 2.45, 0, .13 * c, 2.45 + .13 * s, 0, .035, "Gold", 6, .004)
def gift():
    box(0, 0, 0, .36, .24, .36, bevel=.008); box(0, .23, 0, .39, .06, .39, bevel=.008); box(0, 0, 0, .06, .295, .395, "PetalB", .003); box(0, 0, 0, .395, .295, .06, "PetalB", .003)
    for s in (-1, 1): ring(s * .06, .325, 0, .05, .013, "PetalB", 'Z', 18)
def umbrella():
    cyl(0, 0, 0, .26, .07, "Stone", bevel=.02); cyl(0, .05, 0, .024, 2.3, "Light"); ball(0, 2.37, 0, .04, .04, .04, "Light", 12); n = 8
    for k in range(n):
        a, b = k * 2 * math.pi / n, (k + 1) * 2 * math.pi / n; r = 1.22; vs = [P(0, 2.33, 0), P(r * math.cos(a), 1.85, r * math.sin(a)), P(r * math.cos(b), 1.85, r * math.sin(b)), P(r * math.cos(b), 1.72, r * math.sin(b)), P(r * math.cos(a), 1.72, r * math.sin(a))]
        me = bpy.data.meshes.new("u"); me.from_pydata(vs, [], [(0, 1, 2), (1, 4, 3, 2)]); o = bpy.data.objects.new("u", me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); s = o.modifiers.new("s", 'SOLIDIFY'); s.thickness = .015; bpy.ops.object.modifier_apply(modifier="s"); finish(o, "Light" if k % 2 else "Tint", smooth=False); tube(0, 1.98, 0, .8 * math.cos(a), 1.99, .8 * math.sin(a), .008, "Light", 6)
def lounger():
    for s in (-1, 1): box(s * .29, .26, -.2, .05, .06, 1.4, "Wood", .01); [box(s * .29, 0, z, .05, .28, .05, "Wood", .01) for z in (-.8, .35)]
    box(0, .31, -.27, .6, .08, 1.26, "Tint", .035); slanted(0, .6, .62, .6, .76, .08, "Tint", math.radians(38), .035); box(0, .78, .74, .4, .09, .16, "Light", .04)
def grill():
    for x in (-.3, .3):
        for z in (-.16, .16): box(x, 0, z, .035, .7, .035, "Metal", .004)
    box(0, .22, 0, .64, .025, .36, "Metal", .004); box(0, .66, 0, .7, .2, .46, bevel=.04); prism([(-.23, .86), (.23, .86), (.21, .98), (.12, 1.07), (-.05, 1.08), (-.19, .99)], -.35, .35, "Tint", .02); tube(-.22, .93, -.27, .22, .93, -.27, .014, "Chrome"); box(-.45, .8, 0, .2, .025, .4, "Wood", .006); box(.45, .8, 0, .2, .025, .4, "Wood", .006); lying(0, .77, -.24, .035, .02, "Chrome", 'Z')
    for s in (-1, 1): lying(s * .36, .08, .16, .08, .04, "Rubber")
def basketball_hoop():
    box(0, 0, .45, .9, .16, .3, "Dark", .03); tube(0, .1, .45, 0, 3.1, .3, .06, "Metal"); tube(0, 2.95, .3, 0, 2.95, -.05, .04, "Metal"); box(0, 2.6, -.08, 1.8, 1.05, .04, "Light", .015); box(0, 2.72, -.105, .6, .04, .01, "Tint", 0); box(0, 3.12, -.105, .6, .04, .01, "Tint", 0)
    for s in (-1, 1): box(s * .28, 2.72, -.105, .04, .44, .01, "Tint", 0)
    ring(0, 2.72, -.38, .23, .014, "Tint", 'Y')
    for k in range(12): a = k * math.pi / 6; tube(.23 * math.cos(a), 2.71, -.38 + .23 * math.sin(a), .13 * math.cos(a + .5), 2.3, -.38 + .13 * math.sin(a + .5), .005, "Light", 5)
def goal():
    for s in (-1, 1): tube(s * 1.46, 0, -.5, s * 1.46, 1.96, -.5, .045, "Light"); tube(s * 1.46, 1.96, -.5, s * 1.46, 0, .55, .02, "Metal", 8); tube(s * 1.46, 0, -.5, s * 1.46, 0.02, .55, .02, "Metal", 8)
    tube(-1.5, 1.96, -.5, 1.5, 1.96, -.5, .045, "Light"); tube(-1.46, .02, .55, 1.46, .02, .55, .02, "Metal", 8)
    for i in range(15): x = -1.4 + i * .2; tube(x, 1.94, -.48, x, .02, .54, .006, "Light", 4)
    for i in range(10): t = i / 10; tube(-1.46, 1.96 * (1 - t), -.5 + 1.05 * t, 1.46, 1.96 * (1 - t), -.5 + 1.05 * t, .006, "Light", 4)
def scarecrow():
    cyl(0, 0, 0, .03, 1.55, "Wood"); tube(-.6, 1.15, 0, .6, 1.15, 0, .025, "Wood"); box(0, .72, 0, .36, .5, .18, "Tint", .06); tube(-.12, 1.12, 0, -.5, 1.14, 0, .07, "Tint"); tube(.12, 1.12, 0, .5, 1.14, 0, .07, "Tint"); ball(0, 1.4, 0, .13, .15, .13, "Hay", 18); cyl(0, 1.5, 0, .24, .02, "Trunk"); cyl(0, 1.51, 0, .13, .2, "Trunk", .07)
    for s in (-1, 1): ball(s * .05, 1.43, -.12, .016, .02, .01, "Dark", 8); box(s * .09, .35, 0, .14, .4, .15, "Dark", .04); [tube(s * .56, 1.15, 0, s * .6, 1.15 + d, d * .5, .008, "Hay", 5) for d in (-.08, -.03, .03, .08)]
def hay_bale(): lying(0, .5, 0, .5, 1.1, "Hay", bevel=.04, n=28); [ring(x, .5, 0, .503, .012, "Wood", 'X') for x in (-.3, .3)]; [ring(s * .55, .5, 0, r, .01, "Food", 'X', 24) for s in (-1, 1) for r in (.12, .24, .36)]
def wheelbarrow():
    prism([(-.35, .28), (.25, .28), (.45, .58), (-.6, .58)], -.3, .3, bevel=.02); prism([(-.32, .56), (.42, .56), (.44, .585), (-.57, .585)], -.27, .27, "Soil")
    for s in (-1, 1): tube(s * .2, .2, -.55, s * .26, .5, .72, .02, "Wood"); tube(s * .22, .3, .2, s * .25, 0, .3, .015, "Metal")
    lying(0, .17, -.55, .17, .08, "Rubber"); lying(0, .17, -.55, .06, .1, "Metal")
def ladder():
    for s in (-1, 1): tube(s * .22, 0, -.3, s * .18, 2.35, 0, .025); tube(s * .22, 0, .3, s * .18, 2.35, 0, .02, "Metal")
    for k in range(8): t = (k + .6) / 8.4; w = .22 - .04 * t; tube(-w, 2.35 * t, -.3 * (1 - t), w, 2.35 * t, -.3 * (1 - t), .016, "Metal", 8)
    box(0, 2.33, 0, .42, .05, .14, bevel=.01)

# ---- buildings ----

def shop():
    box(0, 0, 0, 6.8, 3.9, 5.6, bevel=.01); box(0, 0, 0, 7, .3, 5.8, "Stone", .02); box(0, 3.85, 0, 7, .35, 5.8, "Stone", .03); box(0, 3.0, -2.86, 6.4, .7, .1, "Dark", .02); words("SHOP", 0, 3.35, -2.93, .5, "Glow")
    for s in (-1, 1): box(s * 2.05, .5, -2.82, 2.4, 2.0, .06, "Window", 0); box(s * 2.05, .42, -2.86, 2.6, .1, .16, "Light", .01); box(s * 2.05, .5, -2.86, .05, 2.0, .05, "Light", .005); window(s * 1.6, 1.4, 2.8, 1.0, 1.2, 'z', 1); [window(z, 1.4, 3.4, 1.0, 1.2, 'x', s) for z in (-1.3, 1.3)]
    box(0, 0, -2.84, 1.05, 2.4, .1, "Door", .02); box(0, .9, -2.9, .7, 1.2, .03, "Window", 0); ball(.4, 1.1, -2.93, .035, .035, .035, "Chrome", 12)
    for i in range(13): slanted(-3.0 + i * .5, 2.72, -3.15, .5, .05, .75, "Berry" if i % 2 else "Cloth", math.radians(-28), 0)
def church():
    box(0, 0, 1.0, 5.4, 4.6, 7.6, bevel=.01); prismz([(-2.7, 4.6), (2.7, 4.6), (0, 7.3)], -2.78, 4.78, "Tint"); bpy.context.view_layer.update(); k = len(parts); pitched(5.4, 4.6, 2.7, 7.6, .25); [setattr(o, 'location', P(0, 0, 1.0)) for o in parts[k:]]
    for o in parts[k:]: bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.ops.object.transform_apply(location=True)
    box(0, 0, -3.6, 2.5, 7.4, 2.4, bevel=.01); box(0, 7.3, -3.6, 2.7, .22, 2.6, "Stone", .02); cyl(0, 7.5, -3.6, 1.75, 3.1, "Roof", .02, n=4); parts[-1].rotation_euler = (0, 0, 0); box(0, 10.4, -3.6, .07, .9, .07, "Gold", .01); box(0, 10.85, -3.6, .5, .08, .07, "Gold", .01)
    box(0, 0, -4.83, 1.2, 2.3, .1, "Door", .02); prismz([(.6 * math.cos(a * math.pi / 12), 2.3 + .55 * math.sin(a * math.pi / 12)) for a in range(13)], -4.88, -4.78, "Window"); lying(0, 4.4, -4.82, .5, .08, "Window", 'Z'); ring(0, 4.4, -4.86, .52, .06, "Stone", 'Z'); box(0, 0, -5.0, 1.9, .16, .5, "Stone", .02)
    for s in (-1, 1): box(s * 1.24, 5.6, -3.6, .06, 1.1, .7, "Dark", .02); [window(z, 1.5, 2.7, .7, 1.9, 'x', s) for z in (-1.1, .6, 2.3, 4.0)]
    box(0, 5.6, -4.81, .7, 1.1, .06, "Dark", .02); box(0, 0, .8, 5.6, .3, 8, "Stone", .02)
def barn():
    prof = [(-3.4, 0), (3.4, 0), (3.4, 3.2), (2.3, 4.9), (0, 5.9), (-2.3, 4.9), (-3.4, 3.2)]; prismz(prof, -4.3, 4.3); r = [(-3.6, 3.0), (-2.4, 4.95), (0, 6.0), (2.4, 4.95), (3.6, 3.0), (3.6, 3.16), (2.42, 5.1), (0, 6.16), (-2.42, 5.1), (-3.6, 3.16)]; prismz(r, -4.5, 4.5, "Roof")
    box(0, 0, -4.32, 2.8, 2.9, .08, "Door", .01)
    for x in (-1.4, 0, 1.4): box(x, 0, -4.37, .12, 2.9, .06, "Light", .005)
    for y in (0, 2.8): box(0, y, -4.37, 2.9, .12, .06, "Light", .005)
    for s in (-1, 1):
        tube(s * 1.35, .1, -4.38, s * .07, 2.8, -4.38, .05, "Light", 4); box(s * 3.36, 0, -4.32, .14, 3.2, .08, "Light", .005); [window(z, 1.2, 3.4, .8, .8, 'x', s) for z in (-2.4, 0, 2.4)]
    box(0, 3.9, -4.32, 1.0, 1.0, .06, "Door", .01); box(0, 4.9, -4.33, 1.2, .1, .1, "Light", .005); window(0, 1.2, 4.3, 1.0, 1.0, 'z', 1); cyl(0, 5.95, 0, .35, .55, "Metal", .3, n=16); cyl(0, 6.45, 0, .42, .3, "Roof", .02, n=16)
def lighthouse():
    cyl(0, 0, 0, 2, .5, "Stone", 1.9, .05); n = 5
    for i in range(n): y = .5 + i * 1.7; r1, r2 = 1.45 - i * .13, 1.45 - (i + 1) * .13; cyl(0, y, 0, r1, 1.7, "Tint" if i % 2 == 0 else "Light", r2)
    cyl(0, 9.0, 0, 1.15, .16, "Dark", bevel=.03); cyl(0, 9.16, 0, .62, 1.15, "Glow"); cyl(0, 10.3, 0, .85, .12, "Dark"); lathe([(.82, 10.4), (.6, 10.9), (.2, 11.25), (.05, 11.4), (.03, 11.9), (0, 12)], "Tint")
    for k in range(10): a = k * math.pi / 5; tube(1.08 * math.cos(a), 9.1, 1.08 * math.sin(a), 1.08 * math.cos(a), 9.7, 1.08 * math.sin(a), .02, "Dark", 6); tube(.64 * math.cos(a), 9.16, .64 * math.sin(a), .64 * math.cos(a), 10.3, .64 * math.sin(a), .025, "Dark", 6)
    ring(0, 9.7, 0, 1.08, .025, "Dark", 'Y'); box(0, .4, -1.42, .8, 1.8, .16, "Door", .02); [box(0, y, z, .4, .6, .12, "Window", .01) for y, z in ((3.4, -1.22), (6.1, -1.02))]
def castle():
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * 3.9, sz * 3.9; cyl(x, 0, z, 1.05, 6, "Tint", 1.0, n=28); cyl(x, 5.8, z, 1.2, .5, "Tint", n=28); [box(x + 1.05 * math.cos(k * math.pi / 4), 6.3, z + 1.05 * math.sin(k * math.pi / 4), .34, .4, .34, bevel=.02) for k in range(8)]; cyl(x, 6.35, z, .95, 1.8, "Roof", .02, n=28); box(x, 3.6, z - 1.05, .22, .8, .1, "Dark", .01)
    for s in (-1, 1): box(s * 3.9, 0, 0, .9, 4.2, 6.4, bevel=.02); [box(s * 3.9, 4.2, -2.7 + i * .9, .95, .45, .45, bevel=.02) for i in range(7)]
    box(0, 0, 3.9, 6.4, 4.2, .9, bevel=.02); [box(-2.7 + i * .9, 4.2, z, .45, .45, .95, bevel=.02) for i in range(7) for z in (-3.9, 3.9)]
    box(0, 0, -3.9, 6.4, 4.2, .9, bevel=.02); box(0, 0, -4.0, 2.6, 5.0, 1.2, bevel=.02); [box(-1.05 + i * .7, 5.0, -4.0, .4, .4, 1.2, bevel=.02) for i in range(4)]; box(0, 0, -4.6, 1.6, 2.2, .1, "Door", .02); prismz([(.8 * math.cos(a * math.pi / 12), 2.2 + .7 * math.sin(a * math.pi / 12)) for a in range(13)], -4.65, -4.55, "Door")
    box(0, 0, .8, 3.6, 6.2, 3.6, bevel=.03); [box(-1.5 + i * .75, 6.2, .8 + s * 1.65, .4, .4, .3, bevel=.02) for i in range(5) for s in (-1, 1)]; cyl(0, 6.2, .8, .05, 2.0, "Metal"); box(.42, 7.6, .8, .8, .5, .03, "Berry", .005)
def school():
    box(0, 0, 0, 11.6, 4.4, 6.8, bevel=.01); box(0, 0, 0, 12, .3, 7, "Stone", .02); box(0, 4.3, 0, 12, .3, 7, "Stone", .03); box(0, 0, -3.3, 3.2, 5.6, 1.0, bevel=.01); prismz([(-1.8, 5.5), (1.8, 5.5), (0, 6.6)], -3.85, -2.7, "Roof"); lying(0, 4.9, -3.82, .42, .06, "Light", 'Z'); ring(0, 4.9, -3.84, .43, .04, "Dark", 'Z'); tube(0, 4.9, -3.88, 0, 5.2, -3.88, .02, "Dark", 6); tube(0, 4.9, -3.88, .2, 4.9, -3.88, .02, "Dark", 6); words("SCHOOL", 0, 3.75, -3.83, .55, "Light")
    for s in (-1, 1): box(s * .47, .1, -3.82, .88, 2.5, .08, "Door", .02); box(s * .47, 1.2, -3.88, .5, 1.0, .03, "Window", 0)
    for x in (2.6, 4.0, 5.2):
        for s in (-1, 1): window(s * x, 1.0, 3.4, .95, 1.1, 'z', -1); window(s * x, 2.7, 3.4, .95, 1.1, 'z', -1); window(s * x, 1.0, 3.4, .95, 1.1, 'z', 1); window(s * x, 2.7, 3.4, .95, 1.1, 'z', 1)
    for z in (-2, 0, 2):
        for s in (-1, 1): window(z, 1.0, 5.8, 1.0, 1.1, 'x', s); window(z, 2.7, 5.8, 1.0, 1.1, 'x', s)
    box(0, 0, -3.95, 2.6, .16, .4, "Stone", .02)
def hospital():
    box(0, 0, 0, 9.7, 8.4, 6.7, bevel=.01); box(0, 0, 0, 10, .4, 7, "Stone", .02); box(0, 8.35, 0, 10, .65, 7, "Light", .03); box(0, 2.9, -3.9, 4.2, .25, 1.6, "Light", .03); [cyl(s * 1.9, 0, -4.5, .09, 2.9, "Metal") for s in (-1, 1)]; box(0, 0, -3.36, 2.4, 2.5, .08, "Window", 0); box(0, 0, -3.42, .06, 2.5, .05, "Light", .005); box(0, 2.5, -3.4, 2.7, .12, .12, "Light", .01)
    lying(0, 7.3, -3.4, .8, .1, "Light", 'Z'); box(0, 6.8, -3.48, .32, 1.0, .06, "Berry", .01); box(0, 7.14, -3.48, 1.0, .32, .06, "Berry", .01); words("HOSPITAL", 0, 5.95, -3.38, .55, "Berry")
    for y in (1.0, 3.5, 6.1):
        for x in (3.0, 4.2):
            for s in (-1, 1): window(s * x, y, 3.35, .9, 1.3, 'z', -1); window(s * x, y, 3.35, .9, 1.3, 'z', 1)
        for x in (-1.2, 1.2): window(x, y, 3.35, .9, 1.3, 'z', 1)
        for z in (-2.2, 0, 2.2):
            for s in (-1, 1): window(z, y, 4.85, .9, 1.3, 'x', s)
def gas_station():
    box(0, 4.0, -.6, 8, .6, 4.6, bevel=.03); box(0, 4.08, -.6, 8.03, .16, 4.63, "Light", .01); box(0, 3.98, -.6, 7.4, .03, 4.0, "Glow", 0); words("GAS", 0, 4.32, -2.93, .5, "Light"); [cyl(s * 2.7, 0, -.6, .15, 4.0, "Light") for s in (-1, 1)]
    for s in (-1, 1):
        box(s * 1.6, 0, -.6, 1.6, .15, .8, "Stone", .03); box(s * 1.6, .15, -.6, .7, 1.5, .45, bevel=.04); box(s * 1.6, 1.1, -.84, .5, .35, .03, "Screen", .01); box(s * 1.6, .5, -.84, .5, .45, .03, "Light", .01); tube(s * 1.6 + .37, 1.2, -.6, s * 1.6 + .42, .5, -.75, .02, "Rubber"); box(s * 1.6 + .38, 1.15, -.65, .07, .2, .12, "Dark", .02)
    box(0, 0, 2.2, 7.6, 3.2, 1.6, "Light", .02); box(-1.6, .4, 1.38, 3.4, 1.9, .05, "Window", 0); box(1.6, 0, 1.38, 1.1, 2.3, .06, "Door", .02); box(1.6, .9, 1.34, .7, 1.1, .03, "Window", 0); box(0, 3.1, 2.2, 7.8, .22, 1.8, "Tint", .02)
def wall(): box(0, 0, 0, 3, 2.4, .18, bevel=.004); box(0, 2.38, 0, 3, .12, .22, "Stone", .01); box(0, 0, 0, 3, .16, .22, "Stone", .01)
def gate():
    for s in (-1, 1): box(s * .93, 0, 0, .14, 1.25, .14, bevel=.015); ball(s * .93, 1.3, 0, .075, .075, .075, "Tint", 16); [box(s * (.12 + i * .17), .12, 0, .05, .85 + .12 * (1 - i / 4), .03, bevel=.006) for i in range(5)]; box(s * .44, .25, .02, .84, .07, .03, bevel=.006); box(s * .44, .75, .02, .84, .07, .03, bevel=.006)
    box(.05, .72, -.03, .05, .1, .03, "Metal", .006)
def door():
    for s in (-1, 1): box(s * .46, 0, 0, .08, 2.1, .15, "Light", .01)
    box(0, 2.02, 0, 1, .08, .15, "Light", .01); box(0, .01, .0, .84, 2.01, .06, bevel=.004); [box(x, y, s * .032, .3, h, .012, bevel=.006) for x in (-.2, .2) for y, h in ((.2, .7), (1.05, .8)) for s in (-1, 1)]; [ball(.35, 1.0, s * .065, .032, .032, .032, "Gold", 14) for s in (-1, 1)]
def stairs():
    for i in range(8): box(0, 0, -1.05 + i * .3, 1.2, .2 * (i + 1) - .05, .3, "Tint", .004); box(0, .2 * (i + 1) - .05, -1.07 + i * .3, 1.24, .05, .33, "Wood", .01)
    for s in (-1, 1): tube(s * .58, .95, -1.1, s * .58, 2.4, 1.08, .03, "Wood"); [tube(s * .58, .2 * (i + 1), -1.05 + i * .3, s * .58, .98 + i * .2, -1.05 + i * .3, .015, "Metal", 8) for i in range(8)]

# ---- vehicles ----

def police_car(): car(); beacon(1.39, .1, 1.1); [box(s * .888, .46, .1, .012, .3, 1.8, "Dark", .003) for s in (-1, 1)]; [box(s * .893, .6, .1, .008, .05, 1.7, "Gold", .002) for s in (-1, 1)]
def taxi(): car(); box(0, 1.39, .1, .5, .16, .2, "Glow", .03); [box(s * (.893), .62 + (i % 2) * .06, -.75 + i * .12, .008, .06, .12, "Dark", 0) for s in (-1, 1) for i in range(15)]
def boxy_van(length, high, front, m="Tint"):
    """The shared body of the van, ambulance and camper. Returns the body, with wheels already cut in."""
    z0, z1 = -length / 2, length / 2; body = prism([(z0, .32), (z0, .85), (z0 + .12, 1.0), (z0 + .75, 1.12), (z0 + front, high - .06), (z0 + front + .15, high), (z1 - .06, high), (z1, high - .1), (z1, .32)], -.98, .98, m, .06, 4)
    prism([(z0 + .78, 1.16), (z0 + front - .02, high - .14), (z0 + front - .06, high - .14), (z0 + .7, 1.14)], -.86, .86, "Glass"); prism([(z0 + 1.0, 1.15), (z0 + front + .05, high - .2), (z0 + 1.95, high - .2), (z0 + 1.95, 1.15)], -.99, .99, "Glass")
    for z in (z0 + .95, z1 - .95):
        for s in (-1, 1): carve(body, s * .95, .36, z, .43, .5); wheel(s * .85, .35, z, .35, .24)
    for s in (-1, 1): box(s * .72, .66, z0 - .0, .34, .16, .06, "Glow", .03); box(s * .86, .75, z1 + .0, .16, .4, .05, "Tail", .02); box(s * 1.03, 1.2, z0 + 1.0, .1, .22, .1, "Dark", .03)
    box(0, .3, z0 - .02, 1.9, .2, .12, "Dark", .04); box(0, .3, z1 + .02, 1.9, .2, .1, "Dark", .04); box(0, .6, z0 - .01, .8, .18, .04, "Dark", .01); return z0, z1
def van(): z0, z1 = boxy_van(4.9, 2.05, 1.6); [box(s * .985, 1.15, .75, .012, .55, 1.7, "Glass", .003) for s in (-1, 1)]; box(0, 1.2, z1, 1.5, .55, .02, "Glass", .005)
def ambulance():
    z0, z1 = boxy_van(5.3, 2.35, 1.7, "Light"); [box(s * .985, 1.0, .8, .012, .16, 3.4, "Tint", 0) for s in (-1, 1)]; beacon(2.35, z0 + 2.0, 1.4)
    for s in (-1, 1): box(s * .99, 1.35, 1.2, .015, .62, .2, "Tint", .003); box(s * .99, 1.56, 1.2, .015, .2, .62, "Tint", .003)
    box(0, 1.35, z1 + .01, .2, .62, .015, "Tint", .003); box(0, 1.56, z1 + .01, .62, .2, .015, "Tint", .003)
def fire_truck():
    box(0, .5, .2, 1.4, .25, 7, "Dark", .02); body = box(0, .72, 1.15, 2.4, 1.75, 5.1, bevel=.05); cab = prism([(-3.7, .5), (-3.7, 1.35), (-3.55, 2.35), (-3.4, 2.5), (-1.5, 2.5), (-1.5, .5)], -1.18, 1.18, "Tint", .06, 4); prism([(-3.725, 1.42), (-3.6, 2.25), (-3.55, 2.25), (-3.68, 1.42)], -1.02, 1.02, "Glass"); prism([(-3.4, 1.42), (-3.3, 2.2), (-1.75, 2.2), (-1.75, 1.42)], -1.19, 1.19, "Glass")
    carve(cab, 0, .52, -2.75, .6, 3); carve(body, 0, .52, 2.1, .6, 3)
    for z in (-2.75, 2.1):
        for s in (-1, 1): wheel(s * 1.0, .5, z, .5, .32)
    for s in (-1, 1): [box(s * 1.205, 1.0, z, .02, 1.1, .85, "Metal", .01) for z in (-.8, .15, 1.1, 3.05)]; box(s * 1.2, .78, .9, .03, .1, 5.4, "Light", .005); box(s * .9, .85, -3.72, .36, .2, .06, "Glow", .03); box(s * 1.0, .9, 3.7, .24, .3, .05, "Tail", .02); box(s * .28, 2.6, .8, .06, .1, 5.2, "Chrome", .01)
    for i in range(14): box(0, 2.62, -1.6 + i * .37, .5, .05, .05, "Chrome", .01)
    box(0, .48, -3.72, 2.3, .28, .14, "Chrome", .04); beacon(2.5, -2.9, 1.7)
def bicycle():
    for z in (-.53, .53): ring(0, .33, z, .31, .022, "Rubber", 'X'); ring(0, .33, z, .285, .01, "Chrome", 'X'); [tube(0, .33, z, 0, .33 + .28 * math.sin(k * math.pi / 6), z + .28 * math.cos(k * math.pi / 6), .003, "Chrome", 4) for k in range(12)]; tube(-.05, .33, z, .05, .33, z, .02, "Metal")
    a, b, c, d = (.33, .53), (.30, .08), (.80, .2), (.82, -.36)     # rear hub, crank, saddle tube top, head
    for (y1, z1), (y2, z2) in ((b, c), (b, d), (c, d)): tube(0, y1, z1, 0, y2, z2, .018)
    for s in (-1, 1): tube(s * .04, *a, s * .02, *b, .01); tube(s * .04, *a, s * .02, .76, .19, .009); tube(s * .045, .33, -.53, s * .03, .72, -.39, .012); tube(s * .02, 1.0, -.33, s * .24, 1.0, -.27, .012, "Dark"); tube(s * .17, 1.0, -.29, s * .25, 1.0, -.265, .018, "Rubber"); tube(s * .07, .30 - s * .16, .08, s * .13, .30 - s * .16, .08, .02, "Dark"); tube(s * .06, .30, .08, s * .07, .30 - s * .16, .08, .01, "Chrome")
    tube(0, .72, -.39, 0, 1.0, -.33, .016, "Chrome"); tube(0, .80, .2, 0, .94, .24, .014, "Chrome"); box(0, .93, .25, .13, .05, .25, "Dark", .02); lying(.03, .30, .08, .09, .01, "Chrome")
def motorcycle():
    for z in (-.72, .72): ring(0, .31, z, .25, .07, "Rubber", 'X'); lying(0, .31, z, .2, .05, "Chrome", n=24); lying(0, .31, z, .07, .14, "Metal")
    box(0, .32, 0, .3, .36, .5, "Metal", .05); [lying(0, .5 + k * .035, -.02, .13, .34, "Dark", 'X', 20) for k in range(3)]; ball(0, .82, -.12, .17, .14, .32); box(0, .72, .42, .26, .1, .62, "Dark", .045); prism([(.4, .5), (1.0, .62), (.95, .74), (.4, .72)], -.1, .1, "Tint", .03)
    for s in (-1, 1): tube(s * .1, .31, -.72, s * .09, .95, -.46, .025, "Chrome"); tube(s * .1, .31, .72, s * .08, .6, .3, .022, "Metal"); tube(s * .04, .98, -.44, s * .34, 1.04, -.3, .016, "Chrome"); tube(s * .24, 1.02, -.35, s * .35, 1.045, -.295, .024, "Rubber"); tube(s * .17, .28, .1, s * .19, .33, .9, .045, "Chrome")
    ball(0, .92, -.56, .1, .1, .08, "Glow", 18); prism([(-.98, .48), (-.72, .62), (-.46, .54), (-.46, .50), (-.72, .57), (-.98, .44)], -.08, .08); box(0, .68, .98, .14, .07, .04, "Tail", .015)
def boat():
    st = [(-2.2, .04, .75), (-1.6, .5, .3), (-.6, .8, .12), (.8, .88, .08), (2.0, .78, .12)]; ring_ = []; vs = []; fs = []
    for z, w, y in st: vs += [P(-w, .85 + (.18 if z < -2 else .06 if z < -1.4 else 0), z), P(-w * .7, y + .12, z), P(0, y, z), P(w * .7, y + .12, z), P(w, .85 + (.18 if z < -2 else .06 if z < -1.4 else 0), z)]
    for i in range(len(st) - 1): fs += [(i * 5 + k, i * 5 + k + 1, i * 5 + k + 6, i * 5 + k + 5) for k in range(4)]
    n = len(vs); fs += [(n - 5, n - 4, n - 3, n - 2, n - 1)]; me = bpy.data.meshes.new("hull"); me.from_pydata(vs, [], fs); me.update(); o = bpy.data.objects.new("hull", me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); s = o.modifiers.new("s", 'SOLIDIFY'); s.thickness = .06; s.offset = 0; bpy.ops.object.modifier_apply(modifier="s"); finish(o, "Tint")
    for z, w in ((-1.0, 1.2), (0, 1.5), (1.1, 1.5)): box(0, .55, z, w, .05, .28, "Wood", .01)
    for s in (-1, 1): tube(s * .75, .92, .3, s * .5, .62, -1.2, .02, "Wood")
def sailboat():
    boat(); tube(0, .3, -.4, 0, 4.4, -.4, .045, "Wood"); tube(0, 1.15, -.4, 0, 1.1, 1.7, .03, "Wood"); prism([(-.36, 1.25), (1.6, 1.2), (-.36, 4.2)], -.012, .012, "Cloth"); prism([(-.46, 3.9), (-2.05, 1.1), (-.46, 1.25)], -.012, .012, "Cloth"); box(0, 4.35, -.28, .01, .16, .26, "Berry", 0)
def airplane():
    lying(0, 1.35, .2, .62, 3.6, "Light", 'Z', bevel=.05); ball(0, 1.35, -1.6, .62, .62, 1.1, "Light"); tube(0, 1.35, 1.95, 0, 1.65, 4.0, .61, "Light", 32, .16); box(0, 1.98, -.3, 9.4, .13, 1.35, bevel=.06); prism([(3.0, 1.75), (3.9, 1.75), (4.05, 2.9), (3.6, 2.9)], -.05, .05, "Tint", .02); box(0, 1.72, 3.6, 2.9, .08, .75, bevel=.035); prism([(-1.35, 1.6), (-.75, 1.98), (1.0, 1.98), (1.2, 1.62)], -.58, .58, "Glass", .04)
    lying(0, 1.35, -2.72, .16, .4, "Tint", 'Z', bevel=.05); slanted(0, 1.35, -2.8, .13, 1.9, .03, "Dark", 0); box(0, 1.2, .1, 1.255, .16, 3.3, "Tint", .02)
    for s in (-1, 1): tube(s * .6, 1.0, -.2, s * 2.4, 1.95, -.2, .04, "Metal"); tube(s * .3, .95, .2, s * .95, .3, .2, .05, "Metal"); lying(s * 1.0, .24, .2, .24, .14, "Rubber")
    tube(0, .9, -1.9, 0, .25, -1.9, .04, "Metal"); lying(0, .2, -1.9, .2, .12, "Rubber")
def helicopter():
    ball(0, 1.45, -.8, .95, .95, 1.55); ball(0, 1.55, -1.35, .82, .75, 1.08, "Glass"); tube(0, 1.75, .3, 0, 2.05, 4.0, .42, "Tint", 24, .12); prism([(3.5, 1.9), (4.2, 1.95), (4.35, 3.0), (3.95, 3.0)], -.04, .04, "Tint", .02); box(0, 2.2, -.5, .6, .4, 1.2, bevel=.1); cyl(0, 2.55, -.5, .07, .35, "Metal"); box(0, 2.85, -.5, 7, .035, .24, "Dark", .01); box(0, 2.85, -.5, .24, .035, 7, "Dark", .01); [slanted(.14, 2.45, 3.95, .02, 1.1, .09, "Dark", a) for a in (.4, .4 + math.pi / 2)]
    for s in (-1, 1): tube(s * .85, .06, -2.2, s * .85, .06, .9, .05, "Metal"); tube(s * .85, .06, -1.5, s * .5, .75, -1.3, .035, "Metal"); tube(s * .85, .06, .2, s * .5, .75, 0, .035, "Metal"); box(s * .4, 1.95, 3.4, .7, .04, .3, bevel=.01)
def train():
    for s in (-1, 1): box(s * .72, 0, 0, .08, .1, 8, "Metal", .01)
    for i in range(13): box(0, 0, -3.84 + i * .64, 2.2, .06, .24, "Wood", .01)
    box(0, .75, .1, 1.7, .2, 7.2, "Dark", .02); lying(0, 1.65, -1.2, .72, 4.3, "Tint", 'Z', bevel=.03); [ring(0, 1.65, z, .725, .025, "Gold", 'Z') for z in (-3.0, -1.7, -.4, .8)]; lying(0, 1.65, -3.42, .62, .16, "Dark", 'Z'); box(0, .95, 2.2, 2.1, 1.9, 2.4, bevel=.04); box(0, 2.85, 2.2, 2.4, .12, 2.8, "Dark", .05); [box(s * 1.06, 1.75, 2.2, .02, .75, 1.3, "Window", .01) for s in (-1, 1)]; cyl(0, 2.3, -2.9, .2, .75, "Dark", .27); lathe([(0, 2.3), (.3, 2.3), (.28, 2.6), (0, 2.75)], "Gold", 0, -.9); ball(0, 2.25, -3.4, .17, .17, .12, "Glow", 16)
    for z, r in ((-2.6, .38), (-1.3, .58), (.1, .58), (1.5, .58), (2.9, .38)):
        for s in (-1, 1): lying(s * .78, r + .08, z, r, .12, "Berry", bevel=.01); lying(s * .85, r + .08, z, r * .3, .06, "Metal"); [tube(s * .84, r + .08, z, s * .84, r + .08 + r * .86 * math.sin(k * math.pi / 3), z + r * .86 * math.cos(k * math.pi / 3), .025, "Gold", 6) for k in range(6)]
    for s in (-1, 1): box(s * .9, .6, .1, .05, .09, 3.0, "Metal", .01)
    prism([(-4.0, .15), (-3.4, .15), (-3.4, .8), (-3.55, .8)], -.85, .85, "Berry", .02)
def rocket():
    lathe([(0, .7), (.62, .7), (.75, 1.2), (.82, 3.0), (.78, 4.6), (.62, 5.8), (.36, 6.9), (.1, 7.7), (0, 8)], "Light", n=40); lathe([(.625, 5.8), (.365, 6.9), (.105, 7.7), (0, 8.01)], "Tint", n=40); lathe([(.35, .25), (.55, .2), (.42, .7), (.2, .75)], "Dark"); lying(0, 4.4, -.78, .3, .1, "Glass", 'Z', bevel=.02); ring(0, 4.4, -.82, .3, .05, "Metal", 'Z')
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2; c, s = math.cos(a), math.sin(a); vs = [(.66, .9), (.8, 2.4), (1.38, 1.0), (1.38, 0), (1.15, .5)]; me = bpy.data.meshes.new("fin"); pts = [P(r * c + t * s, y, r * s - t * c) for t in (-.05, .05) for r, y in vs]; n = 5; me.from_pydata(pts, [], [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]); me.update(); o = bpy.data.objects.new("fin", me); bpy.context.collection.objects.link(o); finish(o, "Tint", .01)
def skateboard():
    box(0, .085, 0, .2, .018, .6, bevel=.008); slanted(0, .105, -.35, .2, .018, .14, "Tint", math.radians(-20)); slanted(0, .105, .35, .2, .018, .14, "Tint", math.radians(20))
    for z in (-.22, .22): box(0, .05, z, .14, .035, .05, "Metal", .005); [lying(s * .08, .028, z, .028, .035, "Light", n=16) for s in (-1, 1)]

# ---- indoors ----

def armchair():
    box(0, .08, .02, .86, .24, .82, bevel=.05); box(0, .28, -.07, .58, .18, .62, bevel=.06); slanted(0, .62, .33, .84, .68, .2, "Tint", math.radians(8), .08); [box(s * .37, .1, -.03, .17, .5, .8, bevel=.07) for s in (-1, 1)]; [cyl(sx * .34, 0, z, .025, .1, "Wood") for sx in (-1, 1) for z in (-.32, .34)]
def stool(): cyl(0, .45, 0, .19, .05, bevel=.018); [tube(s * .16, 0, z * .16, s * .09, .46, z * .09, .018, "Wood") for s in (-1, 1) for z in (-1, 1)]; ring(0, .18, 0, .175, .01, "Wood", 'Y', 24)
def wardrobe():
    box(0, .06, .01, 1.2, 2.0, .56, bevel=.01); box(0, 0, .02, 1.12, .07, .5, "Dark"); box(0, 2.04, 0, 1.26, .06, .62, "Wood", .015); [box(s * .295, .12, -.28, .575, 1.88, .03, bevel=.008) for s in (-1, 1)]; [box(s * .295, .3, -.297, .4, 1.5, .01, bevel=.004) for s in (-1, 1)]; [cyl(s * .05, .95, -.315, .009, .24, "Metal") for s in (-1, 1)]
def nightstand(): box(0, .1, .01, .48, .41, .42, bevel=.01); box(0, .51, 0, .5, .03, .45, "Wood", .01); [box(0, y, -.205, .44, .17, .02, bevel=.006) for y in (.13, .325)]; [ball(0, y, -.222, .016, .016, .016, "Gold", 12) for y in (.215, .41)]; [cyl(sx * .2, 0, z, .017, .11, "Wood") for sx in (-1, 1) for z in (-.16, .18)]
def washing_machine(): box(0, .02, 0, .6, .86, .58, bevel=.02); lying(0, .4, -.29, .21, .03, "Chrome", 'Z', bevel=.01); lying(0, .4, -.306, .165, .02, "Glass", 'Z'); box(0, .73, -.292, .56, .11, .01, "Light", .004); lying(.18, .785, -.3, .035, .03, "Chrome", 'Z'); box(-.12, .76, -.298, .18, .05, .01, "Screen", .003)
def microwave(): box(0, .01, 0, .5, .29, .36, bevel=.012); box(-.07, .04, -.181, .33, .22, .012, "Glass", .01); box(.18, .04, -.181, .1, .22, .01, "Dark", .005); box(.18, .21, -.187, .08, .03, .006, "Screen", 0); tube(.105, .06, -.195, .105, .24, -.195, .007, "Chrome", 8)
def counter(): box(0, .08, .02, 1.8, .78, .56, bevel=.006); box(0, 0, .04, 1.72, .09, .5, "Dark", 0); box(0, .86, 0, 1.84, .05, .62, "Stone", .01); [box(-.675 + i * .45, .12, -.27, .435, .7, .02, bevel=.008) for i in range(4)]; [tube(-.56 + i * .45, .72, -.295, -.42 + i * .45, .72, -.295, .007, "Metal", 8) for i in range(4)]
def bunk_bed():
    for sx in (-1, 1):
        for sz in (-1, 1): box(sx * .46, 0, sz * 1.0, .08, 1.8, .08, "Wood", .012)
    for y in (.3, 1.2): box(0, y, 0, .92, .12, 2.02, "Wood", .01); box(0, y + .1, 0, .86, .16, 1.96, "Light", .05); box(0, y + .14, -.3, .88, .13, 1.34, "Tint", .045); box(0, y + .24, .74, .56, .1, .34, "Light", .045)
    [box(s * .47, 1.52, .25, .03, .06, 1.5, "Wood", .006) for s in (-1, 1)]; [box(0, y, 1.0, .9, .3, .04, "Wood", .01) for y in (.55, 1.45)]; [tube(-.5, .3 + k * .25, -.9, -.5, .3 + k * .25, -.55, .016, "Wood", 8) for k in range(5)]; [tube(-.5, 0, z, -.5, 1.5, z, .02, "Wood", 8) for z in (-.9, -.55)]
def crib():
    for sx in (-1, 1):
        for sz in (-1, 1): box(sx * .33, 0, sz * .62, .05, .95, .05, bevel=.01)
    for y in (.3, .86): [box(s * .33, y, 0, .035, .05, 1.24, bevel=.008) for s in (-1, 1)]; [box(0, y, s * .62, .64, .05, .035, bevel=.008) for s in (-1, 1)]
    [cyl(s * .33, .33, -.55 + i * .11, .009, .55, n=8) for s in (-1, 1) for i in range(11)]; [cyl(-.24 + i * .12, .33, s * .62, .009, .55, n=8) for s in (-1, 1) for i in range(5)]; box(0, .34, 0, .6, .11, 1.18, "Light", .04); box(0, .4, -.12, .61, .08, .8, "Petal", .035)
def fireplace():
    for s in (-1, 1): box(s * .6, 0, 0, .36, 1.0, .46, bevel=.006)
    box(0, .72, 0, .9, .28, .46, bevel=.006); box(0, 0, .16, .9, .74, .14, "Dark", 0); box(0, 1.0, -.02, 1.6, .1, .5, "Wood", .02); box(0, 0, -.22, 1.5, .05, .1, "Stone", .01); box(0, 1.1, .12, 1.0, .1, .2, bevel=.006); [tube(-.28, .1 + (i // 2) * .09, .02 + (i % 2) * .1, .28, .1 + (i // 2) * .09, .04 + (i % 2) * .08, .045, "Trunk", 10) for i in range(3)]; ball(0, .1, .06, .24, .06, .08, "Glow", 14); box(0, 0, .02, .66, .04, .22, "Metal", .01)
def floor_lamp(): cyl(0, 0, 0, .15, .03, "Metal", bevel=.008); cyl(0, .02, 0, .013, 1.45, "Metal"); lathe([(.225, 1.3), (.15, 1.68), (.143, 1.68), (.218, 1.3)]); ball(0, 1.45, 0, .05, .065, .05, "Glow", 18)
def clock():
    box(0, 0, 0, .5, .3, .34, bevel=.015); box(0, .3, .01, .4, 1.15, .27, bevel=.01); box(0, 1.42, 0, .5, .5, .33, bevel=.015); prismz([(-.27, 1.9), (.27, 1.9), (.1, 2.03), (0, 2.1), (-.1, 2.03)], -.17, .17, "Tint"); lying(0, 1.67, -.17, .19, .015, "Paper", 'Z'); ring(0, 1.67, -.176, .19, .012, "Gold", 'Z'); tube(0, 1.67, -.185, 0, 1.81, -.185, .007, "Dark", 6); tube(0, 1.67, -.185, .09, 1.7, -.185, .009, "Dark", 6); box(0, .42, -.13, .26, .92, .012, "Glass", .004); tube(0, 1.3, -.142, 0, .72, -.142, .007, "Gold", 6); lying(0, .68, -.145, .065, .012, "Gold", 'Z')
    for k in range(12): a = k * math.pi / 6; box(.155 * math.sin(a), 1.66 + .155 * math.cos(a), -.181, .012, .02, .004, "Dark", 0)
def piano():
    box(0, 0, .12, 1.5, 1.2, .38, bevel=.015); box(0, 1.19, .1, 1.54, .04, .44, bevel=.01); box(0, .58, -.18, 1.46, .1, .3, bevel=.01); box(0, .68, -.2, 1.34, .025, .2, "Light", .003); [box(-.62 + i * .0525, .7, -.155, .024, .022, .11, "Dark", .003) for i in range(24) if i % 7 not in (2, 6)]; [box(s * .7, 0, -.2, .07, .6, .22, bevel=.01) for s in (-1, 1)]; [box(s * .7, .58, -.18, .08, .16, .3, bevel=.012) for s in (-1, 1)]; box(0, .85, -.075, .6, .22, .015, "Paper", .002); [box(x, .02, -.14, .05, .02, .14, "Gold", .006) for x in (-.1, 0, .1)]
def guitar():
    body = [(0, .06), (.13, .08), (.19, .19), (.17, .30), (.125, .38), (.145, .46), (.11, .55), (0, .57)]; prismz(body + [(-x, y) for x, y in reversed(body[1:-1])], -.05, .05, "Tint", .008); box(0, .5, -.045, .055, .4, .03, "Trunk", .006); box(0, .88, -.04, .075, .15, .025, "Trunk", .006); lying(0, .4, -.052, .048, .008, "Dark", 'Z'); box(0, .2, -.056, .14, .02, .014, "Trunk", .003); [tube(-.018 + i * .0072, .2, -.066, -.018 + i * .0072, .95, -.066, .0012, "Chrome", 4) for i in range(6)]; [tube(s * .16, 0, .12, 0, .3, .055, .01, "Metal", 8) for s in (-1, 1)]; tube(-.15, .05, -.08, .15, .05, -.08, .009, "Metal", 8); [tube(s * .15, .05, -.08, s * .16, 0, .12, .009, "Metal", 8) for s in (-1, 1)]
def whiteboard(): box(0, .7, 0, 1.8, 1.1, .03, "Chrome", .01); box(0, .74, -.012, 1.72, 1.02, .015, "Light", .004); box(0, .69, -.05, 1.0, .02, .07, "Chrome", .005); [box(s * .8, 0, 0, .04, 1.75, .04, "Metal", .006) for s in (-1, 1)]; [box(s * .8, 0, 0, .05, .04, .56, "Metal", .01) for s in (-1, 1)]; [tube(-.7 + .12 * i, 1.3 + .16 * math.sin(i * 1.1), -.022, -.58 + .12 * i, 1.3 + .16 * math.sin((i + 1) * 1.1), -.022, .006, "Tint", 6) for i in range(8)]; box(.45, .95, -.021, .34, .012, .004, "Berry", 0); box(.45, 1.05, -.021, .5, .012, .004, "Berry", 0)
def easel():
    [tube(s * .32, 0, -.2, s * .05, 1.7, .06, .02, "Wood") for s in (-1, 1)]; tube(0, 0, .42, 0, 1.6, .05, .02, "Wood"); box(0, .72, -.13, .62, .035, .1, "Wood", .006); slanted(0, 1.12, -.07, .66, .75, .025, "Paper", math.radians(9)); slanted(0, 1.0, -.105, .6, .3, .012, "Leaf", math.radians(9)); slanted(0, 1.29, -.06, .6, .3, .012, "Tint", math.radians(9)); ball(.16, 1.33, -.07, .06, .06, .01, "PetalB", 14)
def printer(): box(0, 0, 0, .45, .2, .38, bevel=.02); box(0, .19, .02, .43, .06, .3, "Dark", .015); slanted(0, .3, .15, .24, .2, .006, "Paper", math.radians(20)); box(0, .05, -.24, .28, .01, .16, "Paper", 0); box(.15, .2, -.16, .1, .03, .06, "Screen", .005)
def speaker(): box(0, 0, 0, .34, 1, .34, bevel=.02); [lying(0, y, -.172, r, .015, "Dark", 'Z') for y, r in ((.3, .13), (.62, .1), (.84, .045))]; [ball(0, y, -.17, r * .4, r * .4, .02, "Metal", 16) for y, r in ((.3, .13), (.62, .1), (.84, .045))]
def pool_table(): box(0, .6, 0, 2.4, .22, 1.3, "Wood", .03); box(0, .79, 0, 2.12, .035, 1.02, "Tint", .0); [cyl(x, .815, z, .062, .012, "Dark", n=20) for x in (-1.04, 0, 1.04) for z in (-.5, .5)]; [lathe([(.07, 0), (.08, .1), (.1, .3), (.075, .6)], "Wood", sx * 1.0, sz * .48, 16) for sx in (-1, 1) for sz in (-1, 1)]; r = random.Random(1); [ball(.4 + i * .055, .853, (j - i / 2) * .062, .029, .029, .029, r.choice(["Berry", "PetalB", "SirenBlue", "Leaf", "Dark"]), 12) for i in range(5) for j in range(i + 1)]; ball(-.6, .853, 0, .029, .029, .029, "Light", 12)

# ---- small things ----

def cake(): cyl(0, 0, 0, .175, .012, "Light", bevel=.004); cyl(0, .01, 0, .15, .1, bevel=.015); cyl(0, .11, 0, .105, .08, "Light", bevel=.015); [ball(.13 * math.cos(k * .628), .115, .13 * math.sin(k * .628), .014, .014, .014, "Berry", 10) for k in range(10)]; [(cyl(.055 * math.cos(k * 1.2566), .19, .055 * math.sin(k * 1.2566), .005, .06, "PetalB", n=8), ball(.055 * math.cos(k * 1.2566), .265, .055 * math.sin(k * 1.2566), .006, .014, .006, "Glow", 8)) for k in range(5)]
def pizza(): cyl(0, 0, 0, .2, .022, "Food", bevel=.008, n=36); cyl(0, .02, 0, .175, .008, "PetalB", n=36); [cyl(r * math.cos(a), .027, r * math.sin(a), .025, .006, "Berry", n=14) for r, a in ((.03, .3), (.1, 1.2), (.11, 2.4), (.12, 3.6), (.1, 4.8), (.12, 6.0), (.06, 3.0))]; [ball(.14 * math.cos(k * 1.3), .032, .14 * math.sin(k * 1.3), .014, .004, .008, "Leaf", 8) for k in range(5)]
def apple(): lathe([(0, .012), (.022, 0), (.045, .025), (.05, .055), (.036, .085), (.014, .088), (0, .076)]); cyl(0, .076, 0, .003, .024, "Trunk", n=6); ball(.012, .094, 0, .013, .003, .007, "Leaf", 8)
def teddy_bear():
    ball(0, .17, 0, .13, .15, .11); ball(0, .38, 0, .105, .1, .095); ball(0, .16, -.07, .08, .1, .05, "Hay"); ball(0, .355, -.085, .045, .035, .035, "Hay"); ball(0, .368, -.118, .014, .01, .008, "Dark", 10)
    for s in (-1, 1): ball(s * .08, .46, 0, .035, .035, .02); ball(s * .042, .395, -.085, .011, .011, .008, "Dark", 10); tube(s * .1, .27, -.02, s * .165, .13, -.09, .042, "Tint", 16, .036); ball(s * .165, .13, -.09, .038, .038, .038); tube(s * .07, .08, -.04, s * .095, .055, -.17, .052, "Tint", 16, .045); ball(s * .097, .053, -.175, .047, .05, .03); ball(s * .097, .055, -.2, .03, .032, .01, "Hay")
def trophy(): box(0, 0, 0, .12, .06, .12, "Dark", .008); lathe([(0, .06), (.045, .06), (.015, .1), (.015, .15), (.05, .18), (.08, .26), (.085, .33), (.075, .33), (.05, .2), (0, .19)]); [ring(s * .088, .265, 0, .03, .007, "Tint", 'Z', 18) for s in (-1, 1)]
def globe(): cyl(0, 0, 0, .09, .02, "Wood", bevel=.006); cyl(0, .02, 0, .012, .07, "Gold"); ball(0, .27, 0, .15, .15, .15); r = random.Random(6); [blob(.1505 * math.cos(a) * math.cos(b) * .93, .27 + .1505 * math.sin(b) * .93, .1505 * math.sin(a) * math.cos(b) * .93, .045, "Leaf", .3, 2, i) for i, (a, b) in enumerate((r.uniform(0, 6.28), r.uniform(-.9, .9)) for _ in range(9))]; ring(0, .27, 0, .165, .007, "Gold", 'Z')

# ---- animals and characters ----

def beast(w, h, d, body, neck, headsize, legr, spots=None, snout="Light", tail=.4):
    """A four-legged farm animal: body height, neck length and head size are fractions of its height."""
    leg = h * (1 - body) * .62; by = leg + h * body * .5
    for s in (-1, 1):
        for z in (-d * .24, d * .26): tube(s * w * .27, 0, z, s * w * .25, leg + h * .1, z, legr, "Tint", 12, legr * 1.5); cyl(s * w * .27, 0, z, legr * 1.15, h * .045, "Dark", n=12)
    ball(0, by, d * .02, w * .46, h * body * .5, d * .37); hx, hy, hz = 0, by + h * neck, -d * .42; tube(0, by + h * .06, -d * .26, 0, hy, hz + headsize * .5, w * .24, "Tint", 16, w * .15); ball(0, hy, hz, headsize * .55, headsize * .6, headsize * .95); ball(0, hy - headsize * .22, hz - headsize * .75, headsize * .42, headsize * .38, headsize * .45, snout)
    for s in (-1, 1): ball(s * headsize * .42, hy + headsize * .2, hz - headsize * .35, headsize * .1, headsize * .12, headsize * .1, "Dark", 10); tube(s * headsize * .35, hy + headsize * .4, hz + headsize * .3, s * headsize * .7, hy + headsize * .85, hz + headsize * .4, headsize * .18, "Tint", 8, .004); ball(s * headsize * .18, hy - headsize * .15, hz - headsize * 1.16, headsize * .06, headsize * .07, headsize * .04, "Dark", 8)
    tube(0, by + h * .1, d * .37, 0, by - h * .22, d * .47, .02, "Tint", 8); r = random.Random(3)
    if spots: [ball(sx * w * .33, by + r.uniform(-.1, .2) * h * body, r.uniform(-.24, .3) * d, w * .16, h * body * .22, d * .1, spots, 14) for sx in (-1, 1) for _ in range(3)]
    return by, hy, hz
def horse():
    by, hy, hz = beast(.62, 1.5, 2.0, .42, .29, .2, .05, snout="Dark"); [ball(0, by + .16 + i * .052, -.40 - i * .045, .035, .09, .08, "Dark", 10) for i in range(9)]; [ball(0, by - .08 * i, .85 + .03 * i, .06, .09, .06, "Dark", 10) for i in range(6)]
def cow(): by, hy, hz = beast(.72, 1.4, 2.2, .44, .16, .22, .055, "Dark", "Petal"); ball(0, by - .32, .42, .16, .1, .18, "Petal", 16); [tube(s * .07, hy + .11, hz + .06, s * .16, hy + .24, hz, .025, "Paper", 8, .006) for s in (-1, 1)]
def pig(): by, hy, hz = beast(.5, .75, 1.2, .52, .06, .18, .035, None, "Petal"); ring(0, by + .06, .56, .04, .014, "Tint", 'Z', 14)
def sheep():
    r = random.Random(9); [cyl(s * .14, 0, z, .03, .36, "Dark", n=10) for s in (-1, 1) for z in (-.27, .3)]; [ball(x, .56 + y, z, .13, .13, .14, "Tint", 12) for x, y, z in ((r.uniform(-.13, .13), r.uniform(-.12, .16), r.uniform(-.4, .4)) for _ in range(34))]; ball(0, .56, 0, .22, .23, .45, "Tint", 18); ball(0, .74, -.54, .09, .11, .15, "Dark", 16); ball(0, .84, -.46, .1, .08, .1, "Tint", 12); [ball(s * .12, .77, -.47, .06, .025, .035, "Dark", 10) for s in (-1, 1)]; [ball(s * .06, .79, -.64, .014, .016, .01, "Light", 8) for s in (-1, 1)]
def duck(): ball(0, .1, .03, .085, .085, .15); ball(0, .13, .15, .045, .035, .07); tube(0, .12, -.07, 0, .24, -.1, .035, "Tint", 12); ball(0, .27, -.11, .048, .05, .055, "Leaf"); ball(0, .26, -.18, .024, .01, .04, "PetalB", 12); [ball(s * .036, .285, -.135, .008, .009, .007, "Dark", 8) for s in (-1, 1)]; [ball(s * .066, .115, .05, .026, .05, .1, "Light", 14) for s in (-1, 1)]
def bird(): [tube(s * .02, 0, 0, s * .02, .06, .01, .004, "PetalB", 6) for s in (-1, 1)]; ball(0, .1, .01, .045, .05, .075); ball(0, .16, -.05, .036, .036, .038); tube(0, .16, -.085, 0, .155, -.125, .011, "PetalB", 8, .001); prism([(.06, .1), (.15, .09), (.15, .1), (.07, .125)], -.025, .025); [ball(s * .043, .105, .02, .012, .032, .06, "Dark", 12) for s in (-1, 1)]; [ball(s * .025, .17, -.072, .006, .006, .005, "Dark", 6) for s in (-1, 1)]; ball(0, .085, -.03, .034, .036, .045, "Light", 12)
def robot():
    box(0, .62, 0, .46, .5, .3, bevel=.05); box(0, 1.2, 0, .36, .28, .28, bevel=.05); cyl(0, 1.1, 0, .06, .12, "Metal"); box(0, 1.27, -.142, .28, .13, .01, "Screen", .01); [lying(s * .07, 1.335, -.15, .03, .012, "Glow", 'Z', 18) for s in (-1, 1)]; tube(0, 1.47, 0, 0, 1.56, 0, .01, "Metal", 8); ball(0, 1.58, 0, .025, .025, .025, "Siren", 12); box(0, .74, -.155, .24, .2, .012, "Dark", .01); [lying(-.06 + i * .06, .86, -.165, .017, .01, m, 'Z', 12) for i, m in enumerate(("Siren", "PetalB", "Leaf"))]
    for s in (-1, 1): ball(s * .27, 1.03, 0, .06, .06, .06, "Metal", 16); tube(s * .28, 1.03, 0, s * .31, .72, 0, .035, "Metal"); tube(s * .31, .72, 0, s * .29, .5, -.1, .04, "Tint"); box(s * .29, .4, -.12, .08, .1, .09, "Dark", .02); tube(s * .12, .64, 0, s * .12, .12, 0, .05, "Metal"); box(s * .12, 0, -.03, .16, .12, .28, "Tint", .03); lying(s * .12, .38, 0, .06, .12, "Dark", bevel=.01)

def camel():
    by, hy, hz = beast(.66, 2.0, 2.5, .36, .3, .22, .055, tail=.4); ball(0, by + .42, .02, .2, .3, .36); tube(0, by + .1, -.7, 0, by + .02, -.98, .15, "Tint", 14, .13); tube(0, by + .02, -.98, 0, hy, hz + .12, .13, "Tint", 14, .1); box(0, by + .3, .02, .5, .05, .5, "Berry", .02); [box(s * .27, by - .02, .02, .03, .36, .5, "Berry", .01) for s in (-1, 1)]
def chicken():
    [tube(s * .045, 0, 0, s * .045, .13, .01, .008, "PetalB", 8) for s in (-1, 1)]; [tube(s * .045, .006, .02, s * .045, .006, -.05, .007, "PetalB", 6) for s in (-1, 1)]; ball(0, .21, .02, .09, .095, .13); tube(0, .23, -.07, 0, .34, -.1, .05, "Tint", 14, .038); ball(0, .36, -.105, .042, .045, .045); tube(0, .35, -.14, 0, .34, -.18, .014, "PetalB", 8, .002)
    for i in range(3): ball(0, .405 - abs(i - 1) * .012, -.125 + i * .025, .009, .02, .015, "Berry", 10)
    ball(0, .315, -.145, .01, .022, .012, "Berry", 10); [ball(s * .036, .37, -.125, .007, .008, .007, "Dark", 8) for s in (-1, 1)]; [ball(s * .085, .215, .03, .018, .06, .09, "Light", 14) for s in (-1, 1)]; [ball(x, .29, .15, .012, .075, .035, "Dark", 10) for x in (-.02, 0, .02)]

# ---- landmarks and rails ----

def mosque():
    box(0, 0, .6, 8, 4.4, 7.2, bevel=.01); box(0, 4.4, .6, 8.2, .3, 7.4, "Stone", .02); box(0, 0, .6, 8.2, .3, 7.4, "Stone", .02); cyl(0, 4.6, .9, 2.5, .9, bevel=.02, n=40); lathe_at = lambda r, y: [(r, y), (r * 1.06, y + r * .28), (r * .98, y + r * .62), (r * .62, y + r * 1.0), (r * .2, y + r * 1.25), (0, y + r * 1.4)]
    keep = len(parts); lathe(lathe_at(2.4, 5.45), "Gold", n=40); bpy.context.view_layer.update(); parts[-1].location = P(0, 0, .9); bpy.context.view_layer.objects.active = parts[-1]; bpy.ops.object.select_all(action='DESELECT'); parts[-1].select_set(True); bpy.ops.object.transform_apply(location=True); cyl(0, 8.7, .9, .04, .7, "Gold"); ring(0, 9.5, .9, .16, .035, "Gold", 'Z', 24)
    for s in (-1, 1):
        cyl(s * 4.3, 0, -3.3, .62, 7.6, bevel=.02, n=20); cyl(s * 4.3, 7.5, -3.3, .9, .3, "Stone", bevel=.04, n=20); cyl(s * 4.3, 7.8, -3.3, .45, 2.2, n=20); cyl(s * 4.3, 9.95, -3.3, .6, .12, "Stone", n=20); cyl(s * 4.3, 10.05, -3.3, .5, 1.5, "Gold", .02, n=20); cyl(s * 4.3, 11.5, -3.3, .02, .5, "Gold")
    arch = lambda w, h, x: [(x - w / 2, 0.3), (x + w / 2, .3), (x + w / 2, h * .62)] + [(x + w / 2 * math.cos(a * math.pi / 12), h * .62 + h * .3 * math.sin(a * math.pi / 12) ** .8) for a in range(1, 6)] + [(x, h)] + [(x - w / 2 * math.cos(a * math.pi / 12), h * .62 + h * .3 * math.sin(a * math.pi / 12) ** .8) for a in range(5, 0, -1)] + [(x - w / 2, h * .62)]
    box(0, 0, -3.1, 3.2, 5.0, .5, "Stone", .02); prismz(arch(1.9, 3.9, 0), -3.4, -3.3, "Door", 0)
    for x in (-2.7, 2.7): prismz(arch(1.1, 3.3, x), -3.06, -2.98, "Window", 0)
    for s in (-1, 1): [window(z, 1.2, 4.0, .8, 2.0, 'x', s) for z in (-1.5, .4, 2.3)]
def pyramid():
    n = 16; h = 7.2 / n
    for i in range(n): w = 11 * (1 - i / n); box(0, i * h, 0, w, h + .01, w, bevel=.03)
    cyl(0, 7.1, 0, .5, .5, "Tint", .02, n=4); parts[-1].rotation_euler = (0, 0, math.radians(45)); box(0, 0, -5.45, 1.1, 1.7, .5, "Dark", .02); box(0, 1.6, -5.5, 1.7, .4, .5, "Stone", .03); [box(s * .7, 0, -5.5, .3, 1.7, .5, "Stone", .03) for s in (-1, 1)]
def railway():
    prism([(-1.25, 0), (1.25, 0), (1.0, .1), (-1.0, .1)], -.5, .5, "Stone")
    for x in (-.25, .25): box(x, .08, 0, .22, .07, 2.0, "Wood", .01)
    for s in (-1, 1): box(0, .14, s * .72, 1, .03, .12, "Metal", 0); box(0, .16, s * .72, 1, .08, .03, "Metal", 0); box(0, .23, s * .72, 1, .03, .07, "Chrome", 0)
def solar_panel():
    for x in (-.6, .6): box(x, 0, .35, .05, .75, .05, "Metal", .005); box(x, 0, -.4, .05, .22, .05, "Metal", .005); box(x, 0, 0, .05, .05, .9, "Metal", .005)
    slanted(0, .52, 0, 1.6, .05, 1.05, "Chrome", math.radians(32)); slanted(0, .545, 0, 1.52, .03, .98, "SirenBlue", math.radians(32), 0)
    for i in range(5): slanted(-.6 + i * .3, .556, 0, .012, .03, .98, "Light", math.radians(32), 0)

# ---- a third batch: words people used that had no object ----

def tractor():
    prism([(-1.55, .75), (-1.55, 1.35), (-1.45, 1.45), (.1, 1.52), (.1, .75)], -.36, .36, "Tint", .05); box(0, .55, -.55, .5, .3, 2.0, "Dark", .03); box(0, .8, -1.57, .5, .48, .03, "Dark", .01)
    for i in range(5): box(0, .84 + i * .09, -1.59, .46, .02, .02, "Chrome", 0)
    box(0, .7, .75, .95, .62, 1.3, "Tint", .06); box(0, 1.3, .95, .55, .12, .5, "Dark", .05); box(0, 1.4, 1.22, .55, .5, .1, "Dark", .05); tube(0, 1.45, .15, 0, 1.75, .42, .03, "Dark"); ring(0, 1.77, .44, .2, .022, "Dark", 'Y')
    for sx in (-1, 1):
        [tube(sx * .5, 1.3, z, sx * .5, 2.42, z, .035, "Dark", 8) for z in (.12, 1.32)]; wheel(sx * .82, .72, .82, .72, .42); wheel(sx * .62, .42, -1.05, .42, .26); box(sx * .84, 1.4, .82, .46, .06, 1.1, "Tint", .03); lying(sx * .24, 1.25, -1.58, .09, .04, "Glow", 'Z', 20)
        for k in range(16): a = k * math.pi / 8; box(sx * .82, .72 + .72 * math.sin(a) - .03, .82 + .72 * math.cos(a), .4, .06, .07, "Rubber", .01)
    box(0, 2.42, .72, 1.3, .08, 1.55, "Tint", .04); tube(.22, 1.4, -.9, .22, 2.15, -.9, .045, "Metal"); tube(.22, 2.15, -.9, .22, 2.25, -.98, .045, "Metal")
def silo():
    cyl(0, 0, 0, 1.55, .25, "Stone", bevel=.03); cyl(0, .2, 0, 1.45, 6.2, "Tint", n=48); [ring(0, .7 + i * .62, 0, 1.455, .025, "Metal", 'Y', 48) for i in range(10)]; lathe([(1.5, 6.38), (1.5, 6.48), (1.3, 7.0), (.85, 7.45), (.3, 7.68), (0, 7.72)], "Metal"); cyl(0, 7.65, 0, .16, .3, "Dark")
    for s in (-1, 1): tube(s * .2, .1, -1.55, s * .2, 6.7, -1.55, .025, "Dark", 8)
    for i in range(20): tube(-.2, .4 + i * .31, -1.55, .2, .4 + i * .31, -1.55, .016, "Dark", 6)
    box(1.0, .2, -1.1, .7, 1.4, .3, "Door", .02)
def kiosk():
    box(0, 0, 0, 2.4, .12, 2.0, "Stone", .02); box(0, .1, 0, 2.2, .95, 1.8, "Tint", .02); box(0, 1.05, -.98, 2.4, .08, .4, "Wood", .015); box(0, 1.05, .84, 2.2, 1.3, .12, "Tint", .01)
    for sx in (-1, 1): box(sx * 1.04, 1.05, 0, .12, 1.3, 1.8, "Tint", .01); box(sx * .5, 1.13, .7, .7, .75, .14, "Wood", .01); [cyl(sx * (.25 + i * .15), 1.88, .7, .045, .16, "Berry" if i % 2 else "PetalB", n=12) for i in range(4)]
    box(0, 2.32, .05, 2.5, .12, 2.1, "Light", .02); n = 10
    for i in range(n): slanted(-1.125 + i * .25, 2.16, -1.3, .25, .03, .9, "Tint" if i % 2 else "Light", math.radians(-20), .002)
    box(0, 2.44, -.8, 1.8, .42, .08, "Dark", .02); words("KIOSK", 0, 2.52, -.845, .3); [box(x, 1.13, -.95, .16, .1, .12, m, .02) for x, m in ((-.8, "Food"), (-.55, "Berry"), (.6, "Leaf"), (.82, "PetalB"))]
def towel():
    box(0, 0, 0, .8, .02, 1.6, bevel=.008); [box(0, .001, z, .802, .021, .05, "Light", 0) for z in (-.68, -.58, .58, .68)]; [box(x, .004, s * .82, .012, .01, .05, "Light", 0) for x in (-.36 + .06 * i for i in range(13)) for s in (-1, 1)]
def bucket():
    lathe([(0, 0), (.11, 0), (.155, .3), (.145, .3), (.103, .015), (0, .015)]); ring(0, .3, 0, .152, .008, "Tint", 'Y'); pts = [(.155 * math.cos(a * math.pi / 8), .29 + .13 * math.sin(a * math.pi / 8)) for a in range(9)]
    [tube(a[0], a[1], 0, b[0], b[1], 0, .006, "Metal", 8) for a, b in zip(pts, pts[1:])]
def suitcase():
    box(0, .06, 0, .46, .62, .24, bevel=.05); [box(x, .1, s * .121, .02, .54, .012, "Dark", .004) for x in (-.14, -.05, .05, .14) for s in (-1, 1)]; box(0, .06, 0, .465, .62, .015, "Dark", .004)
    for sx in (-1, 1): [ball(sx * .18, .03, z, .03, .03, .03, "Rubber", 14) for z in (-.08, .08)]; tube(sx * .1, .66, .07, sx * .1, .96, .07, .01, "Chrome", 8)
    box(0, .95, .07, .24, .035, .035, "Dark", .012)
def pumpkin():
    for i in range(10): a = i * math.pi / 5; ball(.13 * math.cos(a), .19, .13 * math.sin(a), .125, .18, .125, "Tint", 20)
    tube(0, .33, 0, .03, .46, .01, .035, "Leaf", 8, .022)
def mushroom():
    lathe([(0, 0), (.07, 0), (.055, .1), (.05, .24), (0, .24)], "Paper"); lathe([(.05, .22), (.2, .2), (.215, .235), (.18, .32), (.1, .385), (0, .4)]); r = random.Random(4)
    for i in range(9): a = i * 2.4; q = .05 + .016 * i; ball(q * math.cos(a), .395 - q * q * 2.6, q * math.sin(a), .022, .012, .022, "Light", 12)
def balloon():
    lathe([(0, 1.25), (.02, 1.27), (.09, 1.36), (.155, 1.5), (.17, 1.6), (.15, 1.72), (.09, 1.8), (0, 1.83)]); lathe([(.03, 1.22), (.0, 1.26)]); tube(0, .05, 0, .01, .7, 0, .004, "Paper", 6); tube(.01, .7, 0, 0, 1.25, 0, .004, "Paper", 6); cyl(0, 0, 0, .06, .05, "Tint", .045, .01, 20)
def rabbit():
    ball(0, .12, .04, .085, .1, .13); ball(0, .225, -.1, .058, .056, .068); ball(0, .13, .165, .035, .035, .035, "Light", 14); ball(0, .215, -.168, .01, .008, .007, "Petal", 8)
    for s in (-1, 1): ball(s * .028, .345, -.075, .017, .085, .012, "Tint", 14); ball(s * .028, .345, -.085, .009, .065, .006, "Petal", 12); ball(s * .045, .24, -.135, .009, .01, .008, "Dark", 8); ball(s * .065, .05, .07, .035, .05, .075, "Tint", 14); ball(s * .045, .025, -.08, .022, .025, .045, "Tint", 12)
def penguin():
    ball(0, .42, .02, .19, .32, .17); ball(0, .4, -.035, .155, .28, .145, "Light"); ball(0, .8, -.01, .12, .13, .12); tube(0, .79, -.11, 0, .775, -.23, .03, "PetalB", 10, .004); tube(0, .13, .15, 0, .05, .24, .05, "Tint", 8, .01)
    for s in (-1, 1): ball(s * .06, .83, -.095, .035, .04, .025, "Light", 12); ball(s * .063, .832, -.118, .011, .013, .008, "Dark", 8); tube(s * .17, .6, .02, s * .27, .26, .03, .05, "Tint", 12, .025); ball(s * .085, .03, -.07, .065, .03, .11, "PetalB", 14); ball(s * .1, .74, -.03, .035, .05, .06, "PetalB", 10)
def elephant():
    for s in (-1, 1):
        for z in (-.62, .72): tube(s * .38, 0, z, s * .38, 1.2, z, .2, "Tint", 18, .24); [ball(s * .38 + dx, .05, z - .19, .05, .05, .03, "Paper", 8) for dx in (-.1, 0, .1)]
        ball(s * .62, 1.95, -1.02, .3, .42, .06); ball(s * .2, 2.12, -1.6, .035, .04, .03, "Dark", 10); tube(s * .17, 1.62, -1.55, s * .22, 1.32, -1.98, .05, "Paper", 10, .012)
    ball(0, 1.65, .1, .74, .74, 1.15); ball(0, 1.98, -1.2, .42, .48, .46); pts = [(1.85, -1.55, .19), (1.5, -1.82, .16), (1.05, -1.9, .13), (.62, -1.86, .1), (.38, -2.0, .08), (.32, -2.14, .07)]
    for a, b in zip(pts, pts[1:]): tube(0, a[0], a[1], 0, b[0], b[1], a[2], "Tint", 16, b[2]); ball(0, b[0], b[1], b[2], b[2], b[2], "Tint", 14)
    tube(0, 1.75, 1.2, 0, 1.0, 1.36, .035, "Tint", 8, .02); ball(0, .95, 1.36, .05, .1, .05, "Dark", 10)
def giraffe():
    r = random.Random(5)
    for s in (-1, 1):
        for z in (-.5, .55): tube(s * .2, 0, z, s * .2, 1.75, z, .06, "Tint", 12, .1); cyl(s * .2, 0, z, .075, .1, "Dark", n=12)
        tube(s * .07, 4.12, -1.25, s * .08, 4.36, -1.22, .025, "Tint", 8); ball(s * .08, 4.38, -1.22, .04, .04, .04, "Dark", 10); ball(s * .19, 4.08, -1.18, .1, .05, .03, "Tint", 10); ball(s * .12, 4.03, -1.42, .025, .03, .025, "Dark", 8)
    ball(0, 2.05, .05, .36, .45, .85); tube(0, 2.2, -.5, 0, 3.95, -1.2, .24, "Tint", 18, .12); ball(0, 4.0, -1.35, .14, .15, .24); ball(0, 3.92, -1.58, .1, .09, .14, "Paper", 14); tube(0, 2.1, .85, 0, 1.35, .98, .025, "Tint", 8); ball(0, 1.28, .98, .045, .11, .045, "Dark", 10)
    for i in range(34): a, z = r.uniform(-1.1, 1.1), r.uniform(-.62, .72); k = math.sqrt(max(0, 1 - (z / .87) ** 2)); s = r.choice((-1, 1)); ball(s * .355 * k * math.cos(a), 2.05 + .45 * k * math.sin(a), .05 + z, .035, .075, .085, "Wood", 8)
    for i in range(20): t = .06 + i * .046; a = i * 2.4; q = .24 - .12 * t; ball(q * math.cos(a), 2.2 + 1.75 * t, -.5 - .7 * t + q * math.sin(a), .045, .07, .045, "Wood", 8)
def dinosaur():
    ball(0, 1.75, .1, .52, .62, .95); ball(0, 1.95, -.6, .4, .48, .5); tube(0, 2.05, -.75, 0, 2.75, -1.15, .34, "Tint", 18, .26); ball(0, 2.95, -1.35, .3, .28, .42); box(0, 2.76, -1.85, .4, .24, .75, "Tint", .09); box(0, 2.58, -1.75, .34, .12, .7, "Tint", .05); box(0, 2.69, -1.83, .33, .08, .7, "Berry", .02)
    pts = [(1.75, .8, .42), (1.6, 1.4, .3), (1.5, 2.0, .2), (1.55, 2.6, .11), (1.7, 3.1, .02)]; [tube(0, a[0], a[1], 0, b[0], b[1], a[2], "Tint", 18, b[2]) for a, b in zip(pts, pts[1:])]; ball(0, 1.6, -.1, .42, .5, .8, "Food")
    for s in (-1, 1):
        ball(s * .42, 1.3, .3, .25, .5, .38); tube(s * .45, 1.0, .3, s * .45, .5, .6, .17, "Tint", 14, .11); tube(s * .45, .5, .6, s * .45, .12, .35, .11, "Tint", 14, .1); box(s * .45, 0, .15, .3, .14, .62, "Tint", .05); [tube(s * .45 + dx, .05, -.15, s * .45 + dx, .02, -.3, .04, "Paper", 8, .005) for dx in (-.1, 0, .1)]
        tube(s * .32, 1.95, -.85, s * .36, 1.68, -1.12, .08, "Tint", 12, .06); tube(s * .36, 1.68, -1.12, s * .32, 1.72, -1.35, .06, "Tint", 12, .03); ball(s * .24, 3.05, -1.55, .05, .06, .06, "PetalB", 12); ball(s * .265, 3.05, -1.585, .025, .045, .03, "Dark", 8)
        for i in range(7): z = -2.15 + i * .1; tube(s * .16, 2.78, z, s * .16, 2.68, z, .022, "Light", 6, .002); tube(s * .15, 2.7, z + .04, s * .15, 2.78, z + .04, .018, "Light", 6, .002)
    for i in range(9): z = -.7 + i * .33; y = 2.45 - .02 * i - max(0, i - 4) * .1; tube(0, y - .1, z, 0, y + .14, z + .08, .09, "Leaf", 6, .005)

NAMED = {"bus stop": bus_stop, "phone booth": phone_booth, "parking meter": parking_meter, "vending machine": vending_machine, "flower bed": flower_bed, "picnic table": picnic_table, "swing set": swing_set, "wind turbine": wind_turbine, "water tower": water_tower, "palm tree": palm_tree, "pine tree": pine_tree, "christmas tree": christmas_tree, "basketball hoop": basketball_hoop, "hay bale": hay_bale, "gas station": gas_station,
         "police car": police_car, "fire truck": fire_truck, "washing machine": washing_machine, "bunk bed": bunk_bed, "floor lamp": floor_lamp, "pool table": pool_table, "teddy bear": teddy_bear, "solar panel": solar_panel}
SIZE.update({"walkway": (1, .03, 1.6), "bus stop": (3, 2.5, 1.4), "phone booth": (.9, 2.4, .9), "parking meter": (.2, 1.3, .15), "vending machine": (1, 1.9, .8), "flower bed": (2, .5, .8), "picnic table": (1.8, .75, 1.6), "swing set": (3, 2.2, 1.6), "wind turbine": (6, 11.5, 1.9), "water tower": (3, 8, 3), "palm tree": (3.4, 5, 3.4), "pine tree": (2.4, 5, 2.4), "christmas tree": (1.6, 2.6, 1.6), "basketball hoop": (1.8, 3.7, 1.3), "hay bale": (1.1, 1, 1), "gas station": (8, 4.6, 6),
    "police car": (1.8, 1.55, 4), "fire truck": (2.5, 2.8, 7.5), "washing machine": (.6, .88, .62), "bunk bed": (1, 1.8, 2.1), "floor lamp": (.45, 1.7, .45), "pool table": (2.4, .85, 1.3), "teddy bear": (.4, .5, .34),
    **dict(crosswalk=(2.2, .012, 4.9), mailbox=(.24, 1.15, .45), billboard=(5, 5, .65), barrier=(1.6, 1.1, .55), flagpole=(1.7, 6, .36), dumpster=(2, 1.4, 1.25), slide=(.7, 2, 2.9), seesaw=(.3, 1, 3), sandbox=(2, .35, 2), trampoline=(2.9, .8, 2.9), statue=(1, 3, 1), well=(1.6, 2.4, 1.5), windmill=(5.6, 8.4, 3.4), bridge=(2.6, 1.8, 7), gift=(.4, .38, .4), umbrella=(2.4, 2.4, 2.4), lounger=(.65, .9, 1.8), grill=(1.1, 1.1, .56), goal=(3, 2, 1.1), scarecrow=(1.2, 1.75, .4), wheelbarrow=(.62, .6, 1.45), ladder=(.5, 2.4, .65),
           shop=(7, 4.2, 6.2), church=(6, 11.3, 10), barn=(7.2, 6.8, 9), lighthouse=(4, 12, 4), castle=(10, 8.3, 10), school=(12, 6.6, 8), hospital=(10, 9, 8.2), wall=(3, 2.5, .22), gate=(2, 1.35, .16), door=(1, 2.1, .16), stairs=(1.25, 2.4, 2.4),
           taxi=(1.8, 1.55, 4), van=(2.1, 2.05, 5), ambulance=(2.1, 2.5, 5.4), bicycle=(.5, 1.05, 1.7), motorcycle=(.7, 1.1, 2.05), boat=(1.8, 1, 4.3), sailboat=(1.8, 4.5, 4.3), airplane=(9.4, 3, 7.1), helicopter=(7, 3, 8.4), train=(2.4, 3.1, 8), rocket=(2.1, 8, 2.1), skateboard=(.2, .13, .82),
           armchair=(.92, .98, .88), stool=(.4, .5, .4), wardrobe=(1.26, 2.1, .62), nightstand=(.5, .54, .46), microwave=(.5, .3, .39), counter=(1.84, .91, .62), crib=(.72, .95, 1.3), fireplace=(1.6, 1.2, .54), clock=(.54, 2.1, .36), piano=(1.54, 1.23, .65), guitar=(.4, 1.03, .22), whiteboard=(1.8, 1.8, .56), easel=(.7, 1.7, .66), printer=(.45, .38, .5), speaker=(.34, 1, .36),
           cake=(.35, .28, .35), pizza=(.4, .035, .4), apple=(.1, .1, .1), trophy=(.24, .33, .17), globe=(.34, .44, .34), horse=(.6, 1.75, 2.1), cow=(.78, 1.5, 2.4), pig=(.48, .8, 1.06), sheep=(.52, .92, 1.3), duck=(.2, .33, .42), bird=(.11, .2, .29), robot=(.7, 1.6, .36), camel=(.68, 2.1, 2.5), chicken=(.22, .44, .4), mosque=(9.8, 12, 8), pyramid=(11.4, 7.6, 11.4), railway=(1, .26, 2.5)), "solar panel": (1.6, .85, .95)})
SIZE.update(dict(tractor=(2.1, 2.5, 3.2), silo=(3.1, 8, 3.2), kiosk=(2.5, 2.9, 2.9), towel=(.8, .025, 1.7), bucket=(.32, .43, .32), suitcase=(.47, .98, .27), pumpkin=(.5, .46, .5), mushroom=(.43, .4, .43), balloon=(.34, 1.83, .34), rabbit=(.2, .43, .36),
                 penguin=(.6, .93, .5), elephant=(1.85, 2.45, 3.6), giraffe=(.75, 4.45, 2.7), dinosaur=(1.4, 3.3, 5.3)))
