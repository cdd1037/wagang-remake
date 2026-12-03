shader_type canvas_item;
render_mode unshaded;
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_nearest;
uniform sampler2D palette_lookup : repeat_disable, filter_nearest;

// 0x453C17 passes the saved map rectangle to DarkenIndexedImage with a four-step subtraction.
void fragment() {
    vec3 source = texture(screen, SCREEN_UV).rgb;
    ivec3 rgb = max(ivec3(floor(round(source * 255.0) / 16.0)) - 4, ivec3(0));
    COLOR = vec4(texelFetch(palette_lookup, ivec2(rgb.r * 16 + rgb.g, rgb.b), 0).rgb, 1.0);
}
