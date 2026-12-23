"""Run inside Fleet.blend. Bake evaluated child meshes in each vehicle's local space."""
from pathlib import Path
import bpy
import struct

root = Path(__file__).resolve().parents[1]
graph = bpy.context.evaluated_depsgraph_get()
out = bytearray(b'FLT1')
for name in ('Sedan','Hatch','Crossover','Taxi'):
    origin = bpy.data.objects[name]
    inverse = origin.matrix_world.inverted()
    lookup, indices = {}, []
    for child in sorted(origin.children_recursive, key=lambda x:x.name):
        if child.type not in ('MESH','CURVE','FONT') or child.hide_render:
            continue
        obj = child.evaluated_get(graph)
        transform = inverse @ obj.matrix_world
        normal = transform.to_3x3().inverted().transposed()
        geom = obj.to_mesh()
        geom.calc_loop_triangles()
        points = [transform @ v.co for v in geom.vertices]
        normals = [(normal @ n.vector).normalized() for n in geom.corner_normals]
        colors = []
        for mat in geom.materials:
            bs = mat.node_tree.nodes['Principled BSDF']
            rgb = [round(max(0,min(1,v))**(1/2.2)*255) for v in bs.inputs['Base Color'].default_value[:3]]
            colors.append((*rgb,mat.get('surface',0)))
        for tri in geom.loop_triangles:
            if tri.area < 1e-10:
                continue
            for i in tri.loops:
                x,y,z = points[geom.loops[i].vertex_index]
                nx,ny,nz = normals[i]
                # Unity local +Z is forward. Color alpha encodes the shader's surface class.
                vertex = struct.pack('<6f4B',x,z,y,nx,nz,ny,*colors[tri.material_index])
                indices.append(lookup.setdefault(vertex,len(lookup)))
        obj.to_mesh_clear()
    if not indices or len(lookup)>65535:
        raise ValueError(name+' exceeds 16-bit geometry budget or is empty')
    out.extend(struct.pack('<II',len(lookup),len(indices)))
    out.extend(b''.join(lookup))
    out.extend(struct.pack('<%dH'%len(indices),*indices))
    print(name,len(lookup),'vertices,',len(indices)//3,'triangles')
(root/'Assets/Resources/Atlas/Fleet.bytes').write_bytes(out)
