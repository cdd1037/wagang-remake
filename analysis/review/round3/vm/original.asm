004d05f9  push    ebp
004d05fa  mov     ebp, esp
004d05fc  sub     esp, 0x10
004d05ff  push    4
004d0601  mov     ecx, dword ptr [ebp + 8]
004d0604  call    0x4183f7
004d0609  cmp     eax, 0x80000000
004d060e  je      0x4d0671
004d0610  mov     dword ptr [ebp - 4], eax
004d0613  push    0x54
004d0615  mov     ecx, dword ptr [ebp + 8]
004d0618  call    0x4183f7
004d061d  mov     dword ptr [ebp - 8], eax
004d0620  push    2
004d0622  mov     ecx, dword ptr [ebp + 8]
004d0625  call    0x4183f7
004d062a  and     eax, 0xffff
004d062f  mov     dword ptr [ebp - 0xc], eax
004d0632  push    0x55
004d0634  mov     ecx, dword ptr [ebp + 8]
004d0637  call    0x4183f7
004d063c  mov     dword ptr [ebp - 0x10], eax
004d063f  push    dword ptr [ebp - 8]
004d0642  push    dword ptr [ebp - 4]
004d0645  push    dword ptr [ebp - 0xc]
004d0648  push    dword ptr [ebp - 0x10]
004d064b  call    0x4d06c7
004d0650  add     esp, 0x10
004d0653  cmp     byte ptr [ebp - 8], 1
004d0657  jne     0x4d0667
004d0659  cmp     byte ptr [ebp - 0x10], 0x21
004d065d  jne     0x4d0667
004d065f  mov     ecx, dword ptr [ebp - 0xc]
004d0662  call    0x4d678c
004d0667  mov     eax, 1
004d066c  jmp     0x4d0676
004d066e  nop     
004d066f  nop     
004d0670  nop     
004d0671  mov     eax, 5
004d0676  mov     esp, ebp
004d0678  pop     ebp
004d0679  ret     
004d678c  push    ebp
004d678d  mov     ebp, esp
004d678f  push    ecx
004d6790  call    0x43e4d6
004d6795  add     esp, 4
004d6798  cmp     al, 0xff
004d679a  je      0x4d67ae
004d679c  mov     cl, al
004d679e  call    0x4d3197
004d67a3  cmp     dword ptr [ecx + 0x10], 0
004d67a7  jg      0x4d67ae
004d67a9  call    0x4121b0
004d67ae  mov     esp, ebp
004d67b0  pop     ebp
004d67b1  ret     
004121b0  push    ebp
004121b1  mov     ebp, esp
004121b3  push    1
004121b5  call    0x4d67b8
004121ba  push    0
004121bc  push    0
004121be  call    0x441744
004121c3  mov     esp, ebp
004121c5  pop     ebp
004121c6  ret     
004d67b8  push    ebp
004d67b9  mov     ebp, esp
004d67bb  movzx   eax, byte ptr [ebp + 8]
004d67bf  mov     dword ptr [0x55b028], eax
004d67c4  mov     esp, ebp
004d67c6  pop     ebp
00441744  push    ebp
00441745  mov     ebp, esp
00441747  sub     esp, 8
0044174a  mov     dword ptr [ebp - 8], ecx
0044174d  mov     ecx, dword ptr [ebp - 8]
00441750  call    0x418c90
00441755  and     eax, 0xff
0044175a  cmp     eax, 2
0044175d  je      0x441764
0044175f  jmp     0x441975
00441764  cmp     dword ptr [ebp + 8], 0
00441768  je      0x44179c
0044176a  push    0
0044176c  mov     eax, dword ptr [ebp - 8]
0044176f  mov     cl, byte ptr [eax + 4]
00441772  push    ecx
00441773  mov     ecx, 0x4b4250
00441778  call    0x454f10
00441874  push    3
00441876  mov     ecx, dword ptr [ebp - 8]
00441879  call    0x443120
0044187e  mov     edx, dword ptr [ebp - 8]
00441881  mov     byte ptr [edx + 0x1e], 0
00441885  mov     ecx, dword ptr [ebp - 8]
00441888  call    0x4dbff3
0044188d  mov     ecx, 0x4b3d08
00443120  push    ebp
00443121  mov     ebp, esp
00443123  push    ecx
00443124  mov     dword ptr [ebp - 4], ecx
00443127  mov     eax, dword ptr [ebp - 4]
0044312a  mov     cl, byte ptr [ebp + 8]
0044312d  mov     byte ptr [eax + 0xc], cl
00443130  mov     esp, ebp
00443132  pop     ebp
00443133  ret     4
00443136  int3    
00443137  int3    
00443138  int3    
00443139  int3    
0044313a  int3    
0044313b  int3    
0044313c  int3    
0044313d  int3    
0044313e  int3    
0044313f  int3    
0045780f  mov     ecx, dword ptr [ebp - 0x12c]
00457815  and     ecx, 0xff
0045781b  cmp     ecx, 0x73
0045781e  jge     0x457865
00457820  mov     ecx, dword ptr [ebp - 0x12c]
00457826  and     ecx, 0xff
0045782c  imul    ecx, ecx, 0x24
0045782f  add     ecx, 0x4b2c50
00457835  call    0x45f670
0045783a  cmp     eax, dword ptr [ebp + 8]
0045783d  jne     0x457863
0045783f  mov     dl, byte ptr [ebp - 0x12c]
00457845  mov     byte ptr [ebp - 0x128], dl
0045784b  mov     eax, dword ptr [ebp - 0x12c]
00457851  and     eax, 0xff
00457856  imul    eax, eax, 0x24
00457859  add     eax, 0x4b2c50
0045785e  mov     dword ptr [ebp - 0x10], eax
00457861  jmp     0x457865
00457863  jmp     0x457801
00457865  cmp     dword ptr [ebp - 0x10], 0
00457869  je      0x45910a
0045786f  mov     ecx, dword ptr [ebp - 0x10]
00457872  call    0x418c90
00457877  and     eax, 0xff
0045787c  cmp     eax, 2
0045787f  jne     0x45910a
00457885  mov     ecx, dword ptr [ebp - 0x10]
00457888  call    0x403360
0045788d  push    eax
0045788e  lea     ecx, [ebp - 0x13c]
00457894  call    0x4065a0
00457899  mov     cl, byte ptr [ebp - 0x13b]
0045789f  push    ecx
004596be  cmp     dword ptr [ebp - 4], 0
004596c2  je      0x459771
004596c8  mov     ecx, dword ptr [ebp - 4]
004596cb  call    0x418c90
004596d0  and     eax, 0xff
004596d5  cmp     eax, 2
004596d8  jne     0x459771
00411951  mov     edx, dword ptr [ebp - 0xc]
00411954  and     edx, 0xffff
0041195a  mov     dword ptr [ebp - 0x14], edx
0041195d  cmp     dword ptr [ebp - 0x14], 0
00411961  je      0x411971
00411963  cmp     dword ptr [ebp - 0x14], 1
00411967  je      0x411980
00411969  cmp     dword ptr [ebp - 0x14], 2
0041196d  je      0x411994
0041196f  jmp     0x4119a6
00411971  mov     ecx, 0x4b0770
00411976  call    0x40e1d0
0041197b  mov     dword ptr [ebp - 0x10], eax
0041197e  jmp     0x4119a6
00411980  mov     ecx, 0x4b0770
00411985  call    0x40d28f
0041198a  and     eax, 0xff
0041198f  mov     dword ptr [ebp - 0x10], eax
00411992  jmp     0x4119a6
00411994  mov     ecx, 0x4b0770
00411999  call    0x418c30
0041199e  and     eax, 0xff
004119a3  mov     dword ptr [ebp - 0x10], eax
004119a6  mov     eax, dword ptr [ebp - 8]
004119a9  and     eax, 0xffff
004119ae  mov     dword ptr [ebp - 0x18], eax
004119b1  cmp     dword ptr [ebp - 0x18], 0
004119b5  je      0x4119bf
004119b7  cmp     dword ptr [ebp - 0x18], 1
004119bb  je      0x4119ca
004119bd  jmp     0x4119d6
004119bf  mov     ecx, dword ptr [ebp - 0x10]
004119c2  cmp     ecx, dword ptr [ebp - 4]
004119c5  sbb     eax, eax
004119c7  inc     eax
004119c8  jmp     0x4119e3
004119ca  mov     edx, dword ptr [ebp - 0x10]
004119cd  cmp     edx, dword ptr [ebp - 4]
004119d0  sbb     eax, eax
004119d2  neg     eax
004119d4  jmp     0x4119e3
004119d6  mov     eax, dword ptr [ebp - 0x10]
004119d9  xor     ecx, ecx
004119db  cmp     eax, dword ptr [ebp - 4]
004119de  sete    cl
004119e1  mov     eax, ecx
004119e3  mov     esp, ebp
004119e5  pop     ebp
004119e6  ret     
0040d28f  push    ebp
0040d290  mov     ebp, esp
0040d292  push    ecx
0040d293  mov     dword ptr [ebp - 4], ecx
0040d296  mov     eax, dword ptr [ebp - 4]
0040d299  xor     ecx, ecx
0040d29b  mov     cl, byte ptr [eax + 7]
0040d29e  mov     eax, ecx
0040d2a0  cdq     
0040d2a1  sub     eax, edx
0040d2a3  sar     eax, 1
0040d2a5  mov     esp, ebp
0040d2a7  pop     ebp
0040d2a8  ret     
00414ae8  mov     cl, byte ptr [ebp - 4]
00414aeb  push    ecx
00414aec  mov     ecx, 0x4b0770
00414af1  call    0x418c70
00414af6  jmp     0x414b59
00418c70  push    ebp
00418c71  mov     ebp, esp
00418c73  push    ecx
00418c74  mov     dword ptr [ebp - 4], ecx
00418c77  mov     eax, dword ptr [ebp - 4]
00418c7a  mov     cl, byte ptr [ebp + 8]
00418c7d  mov     byte ptr [eax + 6], cl
00418c80  mov     esp, ebp
00418c82  pop     ebp
00418c83  ret     4
00418c86  int3    
