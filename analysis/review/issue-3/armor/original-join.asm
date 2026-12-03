004d5000  push    ebp
004d5001  mov     ebp, esp
004d5003  cmp     dword ptr [ebp + 0xc], 1
004d5007  je      0x4d501c
004d5009  push    dword ptr [ebp + 0x10]
004d500c  push    dword ptr [ebp + 0xc]
004d500f  push    dword ptr [ebp + 8]
004d5012  call    0x40c28c
004d5017  add     esp, 0xc
004d501a  jmp     0x4d5035
004d501c  cmp     dword ptr [ebp + 8], 0x400
004d5023  jae     0x4d5035
004d5025  push    dword ptr [ebp + 8]
004d5028  call    0x407bb3
004d502d  call    0x433450
004d5032  nop     
004d5033  nop     
004d5034  nop     
004d5035  mov     esp, ebp
004d5037  pop     ebp
004d5038  ret     
0040c3bf  cmp     dword ptr [ebp + 0xc], 1
0040c3c3  ja      0x40c533
0040c3c9  mov     edx, dword ptr [ebp + 8]
0040c3cc  push    edx
0040c3cd  call    0x41a190
0040c3d2  add     esp, 4
0040c3d5  test    eax, eax
0040c3d7  jne     0x40c533
0040c3dd  call    0x40c14f
0040c3e2  and     eax, 0xff
0040c3e7  mov     dword ptr [ebp - 4], eax
0040c3ea  cmp     dword ptr [ebp + 0x10], 0x63
0040c3ee  ja      0x40c407
0040c3f0  push    0x46
0040c3f2  mov     eax, dword ptr [ebp + 0x10]
0040c3f5  push    eax
0040c3f6  mov     ecx, dword ptr [ebp - 4]
0040c3f9  push    ecx
0040c3fa  call    0x47fa89
0040c3ff  add     esp, 0xc
0040c402  mov     dword ptr [ebp - 4], eax
0040c405  jmp     0x40c420
0040c407  mov     edx, dword ptr [ebp + 0x10]
0040c40a  sub     edx, 0x63
0040c40d  mov     dword ptr [ebp + 0x10], edx
0040c410  mov     eax, dword ptr [ebp + 0x10]
0040c413  push    eax
0040c414  mov     ecx, dword ptr [ebp - 4]
0040c417  push    ecx
0040c418  call    0x47fa9e
0040c41d  add     esp, 8
0040c420  cmp     dword ptr [ebp + 0xc], 0
0040c424  je      0x410ee3
0040c42a  nop     
0040c42b  mov     dword ptr [ebp - 0x2c], eax
0040c42e  push    dword ptr [ebp + 8]
0040c431  call    0x407bb3
0040c436  nop     
0040c437  nop     
0040c438  nop     
0040c439  nop     
0040c43a  call    0x4065d0
0040c43f  nop     
0040c440  and     eax, 0xff
0040c445  cmp     eax, dword ptr [ebp - 0x2c]
0040c448  jge     0x40c454
0040c44a  mov     edx, dword ptr [ebp - 0x2c]
0040c44d  sub     edx, eax
0040c44f  mov     dword ptr [ebp - 4], edx
0040c452  jmp     0x40c464
0040c454  mov     dword ptr [ebp - 0x2c], eax
0040c457  xor     eax, eax
0040c459  mov     dword ptr [ebp - 4], eax
0040c45c  jmp     0x40c464
0040c45e  nop     
0040c45f  nop     
0040c460  nop     
0040c461  nop     
0040c462  nop     
0040c463  nop     
0040c464  push    dword ptr [ebp + 8]
0040c467  call    0x407bb3
0040c46c  nop     
0040c46d  nop     
0040c46e  nop     
0040c46f  nop     
0040c470  call    0x406610
0040c475  mov     byte ptr [ebp - 0xc], al
0040c478  mov     eax, dword ptr [ebp - 0xc]
0040c47b  and     eax, 0xff
0040c480  cmp     eax, 0x26
0040c483  jg      0x40c4b5
0040c485  xor     edx, edx
0040c487  mov     ecx, 3
0040c48c  div     ecx
0040c48e  mul     ecx
0040c490  mov     dword ptr [ebp - 0xc], eax
0040c493  cmp     dword ptr [ebp - 4], 0x28
0040c497  jb      0x40c4a2
0040c499  mov     dword ptr [ebp - 0x30], 2
0040c4a0  jmp     0x40c4ac
0040c4a2  cmp     dword ptr [ebp - 4], 0x14
0040c4a6  sbb     eax, eax
0040c4a8  inc     eax
0040c4a9  mov     dword ptr [ebp - 0x30], eax
0040c4ac  mov     cl, byte ptr [ebp - 0xc]
0040c4af  add     cl, byte ptr [ebp - 0x30]
0040c4b2  mov     byte ptr [ebp - 0xc], cl
0040c4b5  cmp     dword ptr [ebp + 0xc], 0
0040c4b9  je      0x410f38
0040c4bf  jmp     0x40c4c8
0040c4c1  nop     
0040c4c2  nop     
0040c4c3  nop     
0040c4c4  nop     
0040c4c5  nop     
0040c4c6  nop     
0040c4c7  nop     
0040c4c8  push    0
0040c4ca  mov     dl, byte ptr [ebp - 4]
0040c4cd  push    edx
0040c4ce  push    dword ptr [ebp + 8]
0040c4d1  call    0x407bb3
0040c4d6  nop     
0040c4d7  nop     
0040c4d8  nop     
0040c4d9  nop     
0040c4da  call    0x4073b8
0040c4df  mov     al, byte ptr [ebp - 0xc]
0040c4e2  push    eax
0040c4e3  push    dword ptr [ebp + 8]
0040c4e6  call    0x407bb3
0040c4eb  nop     
0040c4ec  nop     
0040c4ed  nop     
0040c4ee  nop     
0040c4ef  call    0x40dff0
0040c4f4  push    1
0040c4f6  push    0
0040c4f8  push    dword ptr [ebp + 8]
0040c4fb  call    0x407bb3
0040c500  nop     
0040c501  nop     
0040c502  nop     
0040c503  nop     
0040c504  call    0x407fe7
0040c509  push    1
0040c50b  push    1
0040c50d  push    dword ptr [ebp + 8]
0040c510  call    0x407bb3
0040c515  nop     
0040c516  nop     
0040c517  nop     
0040c518  nop     
0040c519  call    0x407fe7
0040c51e  nop     
0040c51f  nop     
0040c520  push    0
0040c522  push    dword ptr [ebp + 8]
0040c525  call    0x407bb3
0040c52a  nop     
0040c52b  nop     
0040c52c  nop     
0040c52d  nop     
0040c52e  call    0x40dfb0
00410ee3  mov     dword ptr [ebp - 4], eax
00410ee6  cmp     eax, 1
00410ee9  jae     0x410ef4
00410eeb  mov     dword ptr [ebp - 0x2c], 1
00410ef2  jmp     0x410efa
00410ef4  mov     edx, dword ptr [ebp - 4]
00410ef7  mov     dword ptr [ebp - 0x2c], edx
00410efa  mov     eax, dword ptr [ebp - 0x2c]
00410efd  mov     dword ptr [ebp - 4], eax
00410f00  mov     ecx, 0x4ae4c8
00410f05  call    0x40e090
00410f0a  push    eax
00410f0b  push    0
00410f0d  push    0x48bb60
00410f12  call    0x41b51e
00410f17  add     esp, 0xc
00410f1a  push    0
00410f1c  mov     ecx, dword ptr [ebp + 8]
00410f1f  push    ecx
00410f20  mov     ecx, 0x4ae4c8
00410f25  call    0x40e090
00410f2a  push    eax
00410f2b  call    0x41b606
00410f30  add     esp, 0xc
00410f33  jmp     0x40c464
00410f38  push    0
00410f3a  push    dword ptr [ebp + 8]
00410f3d  call    0x407bb3
00410f42  call    0x40e010
00410f47  jmp     0x40c4c8
00407fe7  push    ebp
00407fe8  mov     ebp, esp
00407fea  sub     esp, 0x34
00407fed  push    esi
00407fee  mov     dword ptr [ebp - 0x30], ecx
00407ff1  mov     byte ptr [ebp - 0x2c], 0
00407ff5  mov     byte ptr [ebp - 0x2b], 1
00407ff9  mov     byte ptr [ebp - 0x2a], 2
00407ffd  mov     byte ptr [ebp - 0x29], 3
00408001  mov     byte ptr [ebp - 0x28], 4
00408005  mov     byte ptr [ebp - 0x27], 5
00408009  mov     byte ptr [ebp - 0x26], 6
0040800d  mov     byte ptr [ebp - 0x25], 7
00408011  mov     byte ptr [ebp - 0x24], 8
00408015  mov     byte ptr [ebp - 0x23], 9
00408019  mov     byte ptr [ebp - 0x22], 0xa
0040801d  mov     byte ptr [ebp - 0x21], 0xb
00408021  mov     byte ptr [ebp - 0x20], 0xc
00408025  mov     byte ptr [ebp - 0x1f], 0xd
00408029  mov     byte ptr [ebp - 0x1e], 0xe
0040802d  mov     byte ptr [ebp - 0x1d], 0xf
00408031  mov     byte ptr [ebp - 0x1c], 0x10
00408035  mov     byte ptr [ebp - 0x1b], 0x11
00408039  mov     byte ptr [ebp - 0x1a], 0x12
0040803d  mov     byte ptr [ebp - 0x19], 0x13
00408041  mov     byte ptr [ebp - 0x18], 0x14
00408045  mov     byte ptr [ebp - 0xc], 0x26
00408049  mov     byte ptr [ebp - 0xb], 0x27
0040804d  mov     byte ptr [ebp - 0xa], 0x28
00408051  mov     byte ptr [ebp - 9], 0x29
00408055  mov     byte ptr [ebp - 8], 0x2a
00408059  mov     byte ptr [ebp - 7], 0x2b
0040805d  mov     eax, dword ptr [ebp - 0x30]
00408060  xor     ecx, ecx
00408062  mov     cl, byte ptr [eax + 0x2c]
00408065  mov     eax, ecx
00408067  xor     edx, edx
00408069  mov     ecx, 0x12
0040806e  div     ecx
00408070  cmp     eax, 2
00408073  jbe     0x40807e
00408075  mov     dword ptr [ebp - 0x34], 2
0040807c  jmp     0x408092
0040807e  mov     edx, dword ptr [ebp - 0x30]
00408081  xor     eax, eax
00408083  mov     al, byte ptr [edx + 0x2c]
00408086  xor     edx, edx
00408088  mov     ecx, 0x12
0040808d  div     ecx
0040808f  mov     dword ptr [ebp - 0x34], eax
00408092  mov     dl, byte ptr [ebp - 0x34]
00408095  mov     byte ptr [ebp - 0x14], dl
00408098  mov     eax, dword ptr [ebp - 0x30]
0040809b  xor     ecx, ecx
0040809d  mov     cl, byte ptr [eax + 0x2c]
004080a0  cmp     ecx, 0x30
004080a3  jb      0x4080ab
004080a5  mov     byte ptr [ebp - 0x10], 3
004080a9  jmp     0x4080c5
004080ab  mov     edx, dword ptr [ebp - 0x30]
004080ae  xor     eax, eax
004080b0  mov     al, byte ptr [edx + 0x2c]
004080b3  xor     edx, edx
004080b5  mov     ecx, 0x12
004080ba  div     ecx
004080bc  call    0x427037
004080c1  inc     edx
004080c2  mov     byte ptr [ebp - 0x10], dl
004080c5  cmp     dword ptr [ebp + 0xc], 0
004080c9  je      0x408116
004080cb  push    1
004080cd  mov     dl, byte ptr [ebp - 0x10]
004080d0  push    edx
004080d1  call    0x47fad0
004080d6  add     esp, 8
004080d9  mov     byte ptr [ebp - 0x10], al
004080dc  mov     eax, dword ptr [ebp - 0x10]
004080df  and     eax, 0xff
004080e4  cmp     eax, 1
004080e7  jge     0x408116
004080e9  mov     ecx, dword ptr [ebp - 0x14]
004080ec  and     ecx, 0xff
004080f2  cmp     ecx, 1
004080f5  jge     0x408101
004080f7  mov     byte ptr [ebp - 0x10], 1
004080fb  mov     byte ptr [ebp - 0x14], 0
004080ff  jmp     0x408116
00408101  mov     byte ptr [ebp - 0x10], 3
00408105  push    1
00408107  mov     dl, byte ptr [ebp - 0x14]
0040810a  push    edx
0040810b  call    0x47fad0
00408110  add     esp, 8
00408113  mov     byte ptr [ebp - 0x14], al
00408116  mov     eax, dword ptr [ebp + 8]
00408119  and     eax, 0xff
0040811e  test    eax, eax
00408120  jne     0x4081f3
00408126  mov     byte ptr [ebp - 4], 0
0040812a  jmp     0x408135
0040812c  mov     cl, byte ptr [ebp - 4]
0040812f  add     cl, 1
00408132  mov     byte ptr [ebp - 4], cl
00408135  mov     edx, dword ptr [ebp - 4]
00408138  and     edx, 0xff
0040813e  cmp     edx, 0xe
00408141  jge     0x408171
00408143  mov     eax, dword ptr [ebp - 4]
00408146  and     eax, 0xff
0040814b  push    eax
0040814c  mov     ecx, dword ptr [ebp - 0x30]
0040814f  xor     edx, edx
00408151  mov     dl, byte ptr [ecx + 0x2b]
00408154  mov     ecx, edx
00408156  imul    ecx, ecx, 0x1b
00408159  add     ecx, 0x4abfa0
0040815f  call    0x4095c0
00408164  and     eax, 0xff
00408169  test    eax, eax
0040816b  je      0x40816f
0040816d  jmp     0x408171
0040816f  jmp     0x40812c
00408171  mov     eax, dword ptr [ebp - 4]
00408174  and     eax, 0xff
00408179  cmp     eax, 0xe
0040817c  jge     0x4081ee
0040817e  mov     eax, dword ptr [ebp - 4]
00408181  and     eax, 0xff
00408186  cdq     
00408187  sub     eax, edx
00408189  sar     eax, 1
0040818b  imul    eax, eax, 3
0040818e  lea     ecx, [ebp + eax - 0x2c]
00408192  mov     edx, dword ptr [ebp - 0x14]
00408195  and     edx, 0xff
0040819b  mov     eax, dword ptr [ebp + 8]
0040819e  and     eax, 0xff
004081a3  imul    eax, eax, 3
004081a6  mov     esi, dword ptr [ebp - 0x30]
004081a9  mov     cl, byte ptr [ecx + edx]
004081ac  mov     byte ptr [esi + eax + 0x2e], cl
004081b0  mov     edx, dword ptr [ebp + 8]
004081b3  and     edx, 0xff
004081b9  imul    edx, edx, 3
004081bc  mov     eax, dword ptr [ebp - 0x30]
004081bf  mov     cl, byte ptr [ebp - 0x10]
004081c2  mov     byte ptr [eax + edx + 0x2f], cl
004081c6  mov     edx, dword ptr [ebp - 0x10]
004081c9  and     edx, 0xff
004081cf  cmp     edx, 3
004081d2  sbb     eax, eax
004081d4  and     al, 1
004081d6  add     eax, 0xff
004081db  mov     ecx, dword ptr [ebp + 8]
004081de  and     ecx, 0xff
004081e4  imul    ecx, ecx, 3
004081e7  mov     edx, dword ptr [ebp - 0x30]
004081ea  mov     byte ptr [edx + ecx + 0x30], al
004081ee  jmp     0x4082cf
004081f3  mov     eax, dword ptr [ebp + 8]
004081f6  and     eax, 0xff
004081fb  cmp     eax, 1
004081fe  jne     0x4082cf
00408204  mov     byte ptr [ebp - 4], 0xe
00408208  jmp     0x408213
0040820a  mov     cl, byte ptr [ebp - 4]
0040820d  add     cl, 1
00408210  mov     byte ptr [ebp - 4], cl
00408213  mov     edx, dword ptr [ebp - 4]
00408216  and     edx, 0xff
0040821c  cmp     edx, 0x12
0040821f  jge     0x40824f
00408221  mov     eax, dword ptr [ebp - 4]
00408224  and     eax, 0xff
00408229  push    eax
0040822a  mov     ecx, dword ptr [ebp - 0x30]
0040822d  xor     edx, edx
0040822f  mov     dl, byte ptr [ecx + 0x2b]
00408232  mov     ecx, edx
00408234  imul    ecx, ecx, 0x1b
00408237  add     ecx, 0x4abfa0
0040823d  call    0x4095c0
00408242  and     eax, 0xff
00408247  test    eax, eax
00408249  je      0x40824d
0040824b  jmp     0x40824f
0040824d  jmp     0x40820a
0040824f  mov     eax, dword ptr [ebp - 4]
00408252  and     eax, 0xff
00408257  cmp     eax, 0x12
0040825a  jge     0x4082cf
0040825c  mov     eax, dword ptr [ebp - 4]
0040825f  and     eax, 0xff
00408264  sub     eax, 0xe
00408267  cdq     
00408268  sub     eax, edx
0040826a  sar     eax, 1
0040826c  imul    eax, eax, 3
0040826f  lea     ecx, [ebp + eax - 0xc]
00408273  mov     edx, dword ptr [ebp - 0x14]
00408276  and     edx, 0xff
0040827c  mov     eax, dword ptr [ebp + 8]
0040827f  and     eax, 0xff
00408284  imul    eax, eax, 3
00408287  mov     esi, dword ptr [ebp - 0x30]
0040828a  mov     cl, byte ptr [ecx + edx]
0040828d  mov     byte ptr [esi + eax + 0x2e], cl
00408291  mov     edx, dword ptr [ebp + 8]
00408294  and     edx, 0xff
0040829a  imul    edx, edx, 3
0040829d  mov     eax, dword ptr [ebp - 0x30]
004082a0  mov     cl, byte ptr [ebp - 0x10]
004082a3  mov     byte ptr [eax + edx + 0x2f], cl
004082a7  mov     edx, dword ptr [ebp - 0x10]
004082aa  and     edx, 0xff
004082b0  cmp     edx, 3
004082b3  sbb     eax, eax
004082b5  and     al, 1
004082b7  add     eax, 0xff
004082bc  mov     ecx, dword ptr [ebp + 8]
004082bf  and     ecx, 0xff
004082c5  imul    ecx, ecx, 3
004082c8  mov     edx, dword ptr [ebp - 0x30]
004082cb  mov     byte ptr [edx + ecx + 0x30], al
004082cf  pop     esi
