"""Models and renders the 3D artwork used by the app.

    blender -b --factory-startup -P render.py -- <output folder> [name ...] [--draft]

Every picture has a transparent background. The four keys share one camera, so the app can stack
them and move each one on its own.
"""

import math
import os
import sys

import bpy
from mathutils import Euler, Vector

args = sys.argv[sys.argv.index("--") + 1:]
draft = "--draft" in args
args = [a for a in args if a != "--draft"]
output, wanted = args[0], args[1:]


# MARK: Colors


def rgb(value):
    """Hex to the linear color Blender expects."""
    parts = [int(value[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return (*[c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in parts], 1)


def material(color, roughness=0.32, glow=0.0, metallic=0.0, coat=0.6):
    m = bpy.data.materials.new("m")
    m.use_nodes = True
    s = m.node_tree.nodes["Principled BSDF"].inputs
    s["Base Color"].default_value = rgb(color)
    s["Roughness"].default_value = roughness
    s["Metallic"].default_value = metallic
    s["Coat Weight"].default_value = coat
    s["Coat Roughness"].default_value = 0.12
    if metallic == 0:
        s["Subsurface Weight"].default_value = 0.18
        s["Subsurface Radius"].default_value = (0.4, 0.4, 0.4)
        s["Subsurface Scale"].default_value = 0.25
    s["Emission Color"].default_value = rgb(color)
    s["Emission Strength"].default_value = glow
    return m


def glass(color):
    m = bpy.data.materials.new("glass")
    m.use_nodes = True
    s = m.node_tree.nodes["Principled BSDF"].inputs
    s["Base Color"].default_value = rgb(color)
    s["Roughness"].default_value = 0.04
    s["Alpha"].default_value = 0.4
    s["Coat Weight"].default_value = 1
    s["Emission Color"].default_value = rgb(color)
    s["Emission Strength"].default_value = 0.25
    return m


# MARK: Outlines


def arc(cx, cy, r, start, end, steps=14):
    return [
        (cx + r * math.cos(math.radians(start + (end - start) * i / steps)),
         cy + r * math.sin(math.radians(start + (end - start) * i / steps)))
        for i in range(steps + 1)
    ]


def rounded(w, h, r):
    x, y = w / 2 - r, h / 2 - r
    return arc(x, y, r, 0, 90) + arc(-x, y, r, 90, 180) + arc(-x, -y, r, 180, 270) + arc(x, -y, r, 270, 360)


def squircle(half, power=4.2, steps=120):
    points = []
    for i in range(steps):
        a = 2 * math.pi * i / steps
        c, s = math.cos(a), math.sin(a)
        points.append((half * math.copysign(abs(c) ** (2 / power), c), half * math.copysign(abs(s) ** (2 / power), s)))
    return points


def circle(r, steps=72):
    return arc(0, 0, r, 0, 360 * (steps - 1) / steps, steps - 1)


def moved(outline, dx, dy):
    return [(x + dx, y + dy) for x, y in outline]


def sparkle(r, pinch=0.2, steps=14):
    """Four points with curved sides."""
    points = []
    for q in range(4):
        a = math.radians(90 * q)
        b = math.radians(90 * (q + 1))
        start = Vector((r * math.cos(a), r * math.sin(a)))
        end = Vector((r * math.cos(b), r * math.sin(b)))
        middle = Vector((r * pinch * math.cos((a + b) / 2), r * pinch * math.sin((a + b) / 2)))
        for i in range(steps):
            t = i / steps
            points.append(tuple(start * (1 - t) ** 2 + middle * 2 * t * (1 - t) + end * t ** 2))
    return points


def stroke(path, width, steps=12):
    """A line with round ends and joints, as separate capsule outlines."""
    shapes = []
    for (x0, y0), (x1, y1) in zip(path, path[1:]):
        a = math.degrees(math.atan2(y1 - y0, x1 - x0))
        shapes.append(arc(x1, y1, width / 2, a - 90, a + 90, steps) + arc(x0, y0, width / 2, a + 90, a + 270, steps))
    return shapes


# MARK: Solids


def group(name, parts, location=(0, 0, 0), rotation=(0, 0, 0), order="XYZ"):
    empty = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(empty)
    for part in parts:
        part.parent = empty
    empty.location = location
    empty.rotation_mode = order
    empty.rotation_euler = Euler([math.radians(r) for r in rotation], order)
    return empty


def prism(outline, height, bevel, mat, at=(0, 0, 0)):
    """Extrudes an outline from its base upward and softens the edges."""
    n = len(outline)
    vertices = [(x, y, 0) for x, y in outline] + [(x, y, height) for x, y in outline]
    faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    mesh = bpy.data.meshes.new("prism")
    mesh.from_pydata(vertices, [], faces)
    mesh.validate()
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    ob = bpy.data.objects.new("prism", mesh)
    bpy.context.collection.objects.link(ob)
    ob.location = at
    ob.data.materials.append(mat)
    b = ob.modifiers.new("bevel", "BEVEL")
    b.width = bevel
    b.segments = 8
    b.limit_method = "ANGLE"
    b.angle_limit = math.radians(50)
    b.harden_normals = True
    return ob


def union(outlines, height, bevel, mat, at=(0, 0, 0), cuts=()):
    """Joins overlapping outlines into one solid, then takes the cuts away, before the edges are softened."""
    parts = [prism(o, height, 0, mat, at) for o in outlines]
    base = parts[0]
    base.modifiers.clear()
    # Cuts reach past both faces so no thin skin is left behind.
    holes = [prism(o, height + 0.4, 0, mat, (at[0], at[1], at[2] - 0.2)) for o in cuts]
    for other in parts[1:] + holes:
        other.modifiers.clear()
        m = base.modifiers.new("join", "BOOLEAN")
        m.operation = "DIFFERENCE" if other in holes else "UNION"
        m.object = other
        m.solver = "EXACT"
        other.hide_render = True
        other.hide_viewport = True
    b = base.modifiers.new("bevel", "BEVEL")
    b.width = bevel
    b.segments = 6
    b.limit_method = "ANGLE"
    b.angle_limit = math.radians(50)
    return parts + holes


def ball(r, mat, at=(0, 0, 0), scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, segments=64, ring_count=32, location=at)
    ob = bpy.context.object
    ob.scale = scale
    bpy.ops.object.shade_smooth()
    ob.data.materials.append(mat)
    return ob


def ring(radius, thickness, mat, at=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=radius, minor_radius=thickness, major_segments=96, minor_segments=32, location=at)
    ob = bpy.context.object
    bpy.ops.object.shade_smooth()
    ob.data.materials.append(mat)
    return ob


def cable(points, thickness, mat):
    curve = bpy.data.curves.new("cable", "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = thickness
    curve.bevel_resolution = 8
    curve.use_fill_caps = True
    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(len(points) - 1)
    for p, co in zip(spline.bezier_points, points):
        p.co = co
        p.handle_left_type = p.handle_right_type = "AUTO"
    ob = bpy.data.objects.new("cable", curve)
    bpy.context.collection.objects.link(ob)
    ob.data.materials.append(mat)
    return ob


# MARK: Scene


def reset(camera_at, target, lens):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for device in prefs.devices:
        device.use = device.type == "METAL"
    scene.cycles.device = "GPU"
    scene.cycles.samples = 48 if draft else 220
    scene.cycles.use_denoising = True
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = rgb("BFEBDC")
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.32

    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    bpy.context.collection.objects.link(camera)
    camera.data.lens = lens
    camera.location = camera_at
    camera.rotation_euler = (Vector(target) - Vector(camera_at)).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera
    return scene


def light(at, target, size, power, color="FFFFFF"):
    data = bpy.data.lights.new("light", "AREA")
    data.shape = "DISK"
    data.size = size
    data.energy = power
    data.color = rgb(color)[:3]
    ob = bpy.data.objects.new("light", data)
    bpy.context.collection.objects.link(ob)
    ob.location = at
    ob.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()


def save(scene, name, pixels):
    scene.render.resolution_x = scene.render.resolution_y = pixels // (2 if draft else 1)
    scene.render.filepath = os.path.join(output, f"{name}.png")
    bpy.ops.render.render(write_still=True)
    print("SAVED", name)


# MARK: Keys, one per kind of configuration

KEYS = {
    "rules": ((-1.12, 1.12), "2FBF8F"),
    "skill": ((1.12, 1.12), "F2B84B"),
    "mcp": ((-1.12, -1.12), "37B5C9"),
    "plugin": ((1.12, -1.12), "9BD14B"),
}


def key_symbol(kind, mat, z):
    if kind == "rules":
        return [prism(rounded(w, 0.17, 0.084), 0.12, 0.045, mat, (x, y, z)) for w, x, y in ((1.0, 0, 0.32), (1.0, 0, 0), (0.62, -0.19, -0.32))]
    if kind == "skill":
        return [
            prism(sparkle(0.60), 0.12, 0.035, mat, (-0.08, -0.08, z)),
            prism(sparkle(0.24), 0.12, 0.025, mat, (0.42, 0.42, z)),
        ]
    if kind == "mcp":
        return union([
            rounded(0.86, 0.17, 0.08), arc(0, 0.0, 0.36, 0, -180) + [(-0.36, 0.04), (0.36, 0.04)],
            [(-0.075, -0.62), (0.075, -0.62), (0.075, -0.2), (-0.075, -0.2)],
            [(-0.26, 0), (-0.12, 0), (-0.12, 0.44), (-0.26, 0.44)], [(0.12, 0), (0.26, 0), (0.26, 0.44), (0.12, 0.44)],
        ], 0.12, 0.035, mat, (0, 0.06, z))
    return union(
        [rounded(0.8, 0.8, 0.08), moved(circle(0.165, 40), 0, 0.5), moved(circle(0.165, 40), 0.5, 0)],
        0.12, 0.035, mat, (-0.08, -0.08, z), [moved(circle(0.165, 40), 0, -0.32), moved(circle(0.165, 40), -0.32, 0)])


def render_keys():
    for lit in (True, False):
        for kind, ((x, y), color) in KEYS.items():
            name = f"key-{kind}" + ("" if lit else "-off")
            if wanted and name not in wanted and "keys" not in wanted:
                continue
            scene = reset((-5.0, -8.6, 11.4), (0, 0, 0.2), 86)
            light((-6, -2, 9), (0, 0, 0), 5, 760 if lit else 420)
            light((7, 6, 3), (0, 0, 0), 5, 330 if lit else 260, "9FFFE0")
            light((0, -9, 2), (0, 0, 0), 5, 160 if lit else 90, "C8FFF0")
            body = material(color if lit else "1E5A4B", 0.3, 0.10 if lit else 0)
            symbol = material("FFFFFF" if lit else "5E9C8A", 0.35, 0.35 if lit else 0)
            group("key", [prism(squircle(1.0), 0.72, 0.2, body)] + key_symbol(kind, symbol, 0.70), (x, y, 0))
            save(scene, name, 1100)


# MARK: Single objects


def stage():
    scene = reset((0, -13, 0), (0, 0, 0), 92)
    light((-6, -8, 7), (0, 0, 0), 6, 1500)
    light((7, -1, 4), (0, 0, 0), 4, 1100, "D6FFF2")
    light((2, 6, -5), (0, 0, 0), 5, 500, "8AF5D2")
    return scene


FRONT = 90  # Turns something modeled flat so that it faces the camera.


def plug():
    body, metal, dark = material("FF6B57", 0.3, 0.05), material("F6F7F5", 0.25, 0.05, 0.25), material("E14C3C", 0.4)
    parts = [
        prism(rounded(1.7, 1.25, 0.42), 1.0, 0.22, body, (0, 0, -0.5)),
        prism(rounded(1.98, 0.34, 0.15), 1.24, 0.12, dark, (0, 0.62, -0.62)),
        prism(rounded(0.26, 0.95, 0.08), 0.16, 0.05, metal, (-0.42, 1.15, -0.08)),
        prism(rounded(0.26, 0.95, 0.08), 0.16, 0.05, metal, (0.42, 1.15, -0.08)),
        prism(rounded(0.62, 0.5, 0.16), 0.62, 0.12, dark, (0, -0.78, -0.31)),
        cable([(0, -0.95, 0), (0.0, -1.35, 0), (-0.5, -1.75, 0.1), (-1.15, -1.5, 0), (-1.6, -1.75, -0.1)], 0.15, dark),
    ]
    group("plug", parts, (0.1, 0, 0.12), (FRONT - 14, -34, 22))


def bubble(tail, mat):
    """A rounded box with a tail at the given x, leaning outward."""
    side = math.copysign(1, tail)
    point = [(tail - side * 0.3, -0.7), (tail + side * 0.42, -0.7), (tail + side * 0.52, -1.24), (tail + side * 0.4, -1.3)]
    if side > 0:
        point.reverse()
    return union([rounded(2.3, 1.7, 0.6), point], 0.46, 0.12, mat)


def bubbles():
    front, back, ink = material("FFC24D", 0.3, 0.06), material("33C49A", 0.3, 0.05), material("FFFFFF", 0.35, 0.3)
    check = union(stroke([(-0.42, 0.02), (-0.12, -0.28), (0.46, 0.34)], 0.2), 0.12, 0.04, ink, (0, 0, 0.44))
    cross = union(stroke([(-0.33, -0.33), (0.33, 0.33)], 0.2) + stroke([(-0.33, 0.33), (0.33, -0.33)], 0.2), 0.12, 0.04, ink, (0, 0, 0.44))
    group("back", bubble(-0.5, back) + check, (-0.75, 0.5, 0.72), (FRONT - 8, -10, 14))
    group("front", bubble(0.5, front) + cross, (0.75, -0.6, -0.5), (FRONT - 8, 8, 20))


def plates():
    for z, turn, x, color in ((-0.92, 6, -0.12, "1FA37A"), (-0.16, -19, 0.3, "37B5C9"), (0.62, 20, -0.16, "B8E986")):
        mat = material(color, 0.3, 0.06)
        group("plate", [prism(squircle(1.42), 0.34, 0.13, mat)], (x, 0, z), (40, 0, 45 + turn), "ZYX")


def magnifier():
    rim, handle, lens, star = material("F4FBF8", 0.2, 0.05), material("8E7BFF", 0.3, 0.06), glass("CFFFF0"), material("FFFFFF", 0.3, 0.6)
    parts = [
        ring(1.12, 0.2, rim),
        prism(circle(1.06), 0.12, 0.05, lens, (0, 0, -0.06)),
        prism(rounded(0.34, 0.6, 0.1), 0.34, 0.09, rim, (0, -1.5, -0.17)),
        prism(rounded(0.56, 1.5, 0.27), 0.52, 0.2, handle, (0, -2.38, -0.26)),
        prism(sparkle(0.66), 0.2, 0.06, star, (-0.1, -0.1, 0.05)),
        prism(sparkle(0.25), 0.16, 0.04, star, (0.38, 0.42, 0.05)),
    ]
    group("magnifier", parts, (-0.42, 0, 0.62), (FRONT - 12, 38, 18))


def check():
    disc, ink = material("2FBF8F", 0.28, 0.08), material("FFFFFF", 0.3, 0.35)
    mark = union(stroke([(-0.72, 0.02), (-0.2, -0.52), (0.8, 0.58)], 0.36), 0.26, 0.09, ink, (-0.03, 0, 0.66))
    group("check", [prism(squircle(1.72, 3.2), 0.7, 0.28, disc)] + mark, (0, 0, 0), (FRONT - 12, -8, 24))


def cloud():
    white, arrow = material("F2FBF8", 0.4, 0.08, 0, 0.3), material("2FBF8F", 0.3, 0.06)
    puff = union(
        [rounded(3.5, 1.24, 0.6), moved(circle(0.98), -0.35, 0.52), moved(circle(0.68), 0.85, 0.42)], 0.9, 0.3, white, (0, 0, -0.45))
    up = union(
        stroke([(0, -0.55), (0, 0.45)], 0.26) + stroke([(-0.42, 0.06), (0, 0.48), (0.42, 0.06)], 0.26), 0.24, 0.08, arrow, (-0.12, 0.2, 0.4))
    group("cloud", puff + up, (0, 0, -0.2), (FRONT - 8, -6, 24))


OBJECTS = {"plug": plug, "bubbles": bubbles, "plates": plates, "magnifier": magnifier, "check": check, "cloud": cloud}

render_keys()
for name, build in OBJECTS.items():
    if not wanted or name in wanted:
        scene = stage()
        build()
        save(scene, name, 800)
