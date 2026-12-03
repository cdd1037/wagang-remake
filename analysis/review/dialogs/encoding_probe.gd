extends SceneTree

func _initialize() -> void:
	var raw := PackedByteArray([0xce, 0xde, 0x81, 0x40, 0x20])
	for encoding in ["GBK", "CP936", "936", "GB2312", "UTF-8"]:
		print(encoding, " decode=", var_to_str(raw.get_string_from_multibyte_char(encoding)), " encode=", "无丂".to_multibyte_char_buffer(encoding).hex_encode())
	quit()

