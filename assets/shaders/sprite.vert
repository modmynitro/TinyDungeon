#version 450

// Per-frame camera
layout(push_constant) uniform PushConstants {
    mat4 viewProjection;
} pc;

// Per-instance sprite data (matches SpriteInstance in TinyDungeon.Rendering)
layout(location = 0) in vec2 inPosition;
layout(location = 1) in vec2 inSize;
layout(location = 2) in vec2 inUvMin;
layout(location = 3) in vec2 inUvMax;
layout(location = 4) in vec4 inTint;

layout(location = 0) out vec2 fragUv;
layout(location = 1) out vec4 fragTint;

// Unit quad as two triangles, generated from gl_VertexIndex (no vertex buffer needed).
const vec2 corners[6] = vec2[](
    vec2(0.0, 0.0), vec2(1.0, 0.0), vec2(1.0, 1.0),
    vec2(0.0, 0.0), vec2(1.0, 1.0), vec2(0.0, 1.0)
);

void main() {
    vec2 corner = corners[gl_VertexIndex];
    vec2 world = inPosition + corner * inSize;
    gl_Position = pc.viewProjection * vec4(world, 0.0, 1.0);
    fragUv = mix(inUvMin, inUvMax, corner);
    fragTint = inTint;
}
