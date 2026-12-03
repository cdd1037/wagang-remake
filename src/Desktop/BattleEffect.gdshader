shader_type canvas_item;
render_mode unshaded;

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_nearest;
uniform sampler2D mask_image : repeat_disable, filter_nearest;
uniform sampler2D palette_lookup : repeat_disable, filter_nearest;
uniform bool masked;
uniform bool own_palette;
uniform float p2;
uniform float p3;

void fragment() {
    vec4 picture = texture(TEXTURE, UV);
    vec3 background = texture(screen, SCREEN_UV).rgb;
    vec3 pic4 = floor(round(picture.rgb * 255.0) / 16.0);
    float light = floor((pic4.r + pic4.g + pic4.b) / 3.0);
    float a = round(texture(mask_image, UV).r * 255.0);
    float u = masked ? floor((256.0-a)*(256.0-light*p3)/256.0)
                     : floor(p2*(256.0-light*p3)/16.0);
    float v = 256.0-floor(u*(16.0-p3)/16.0);
    vec3 bg4 = floor(round(background * 255.0) / 16.0);
    vec3 mix4 = clamp(floor((bg4*u+pic4*v)/256.0),vec3(0.0),vec3(15.0));
    if (masked && a == 255.0) { mix4 = pic4; }
    ivec2 palette_cell = ivec2(int(mix4.r*16.0+mix4.g), int(mix4.b));
    vec3 output_rgb = texelFetch(palette_lookup, palette_cell, 0).rgb;
    if (!masked && !own_palette && p2 == 0.0) { output_rgb = picture.rgb; }
    bool unchanged = masked ? (a == 0.0 && p3 == 0.0) : (p2 == 16.0 && p3 == 0.0);
    COLOR = vec4(output_rgb, unchanged ? 0.0 : picture.a);
}
