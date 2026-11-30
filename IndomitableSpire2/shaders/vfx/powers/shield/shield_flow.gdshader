shader_type canvas_item;
render_mode unshaded, blend_add;

uniform sampler2D spectrum : source_color, repeat_enable, filter_linear;
uniform float vertical_speed = 1.0;
uniform float intensity : hint_range(0.0, 1.0) = 0.6784314;
varying vec4 tint;

void vertex() {
    tint = COLOR;
}

void fragment() {
    float rim = texture(TEXTURE, UV).r;
    vec3 hue = texture(spectrum, vec2(UV.x, UV.y + TIME * vertical_speed)).rgb;
    COLOR = vec4(hue * tint.rgb, rim * intensity * tint.a);
}
