0041bf67  push    ebp
0041bf68  mov     ebp, esp
0041bf6a  push    ecx
0041bf6b  mov     dword ptr [0x48b4c8], 0xff
0041bf75  push    4
0041bf77  push    0
0041bf79  push    0
0041bf7b  mov     ecx, 0x4aab68
0041bf80  call    0x47fa40
0041bf85  mov     dword ptr [0x496f60], eax
0041bf8a  push    0
0041bf8c  push    0x16
0041bf8e  push    0x4a1128
0041bf93  call    0x47fd13
0041bf98  add     esp, 0xc
0041bf9b  call    0x41b639
0041bfa0  mov     ecx, 0x4b0770
0041bfa5  call    0x40cb81
0041bfaa  push    0
0041bfac  call    0x41a284
0041bfb1  call    0x4092da
0041bfb6  push    0
0041bfb8  push    0x41c069
0041bfbd  mov     eax, dword ptr [0x4b6a68]
0041bfc2  push    eax
0041bfc3  push    0xc1
0041bfc8  mov     ecx, dword ptr [0x4b6a60]
0041bfce  push    ecx
0041bfcf  call    dword ptr [0x4862a0] DialogBoxParamA
0041bfd5  mov     edx, dword ptr [0x49773c]
0041bfdb  mov     dword ptr [ebp - 4], edx
0041bfde  cmp     dword ptr [ebp - 4], 3
0041bfe2  ja      0x41c00f
0041bfe4  mov     eax, dword ptr [ebp - 4]
0041bfe7  jmp     dword ptr [eax*4 + 0x41c059]
0041bfee  mov     dword ptr [0x48b4c8], 0
0041bff8  jmp     0x41c00f
0041bffa  call    0x41a347
0041bfff  jmp     0x41c00f
0041c001  call    0x4e2000
0041c006  jmp     0x41c00f
0041c008  mov     eax, 0xffff
0041c00d  jmp     0x41c055
0041c00f  cmp     dword ptr [0x48b4c8], 0xff
0041c019  je      0x41c01d
0041c01b  jmp     0x41c01f
0041c01d  jmp     0x41bfb6
0041c01f  jmp     0x4d03ae
0041c024  test    eax, eax
0041c026  jne     0x41c041
0041c028  push    0x48b608
0041c02d  call    0x474bd7
0041c032  add     esp, 4
0041c035  call    0x47c0e9
0041c03a  mov     eax, 0xffff
0041c03f  jmp     0x41c055
0041c041  call    0x426c32
0041c046  mov     dword ptr [0x48bad8], 0xffff
0041c050  mov     eax, dword ptr [0x48b4c8]
0041c055  mov     esp, ebp
0041c057  pop     ebp
0041c058  ret     
0041c069  push    ebp
0041c06a  mov     ebp, esp
0041c06c  sub     esp, 8
0041c06f  mov     eax, dword ptr [ebp + 0xc]
0041c072  mov     dword ptr [ebp - 4], eax
0041c075  cmp     dword ptr [ebp - 4], 0x110
0041c07c  ja      0x41c096
0041c07e  cmp     dword ptr [ebp - 4], 0x110
0041c085  je      0x41c0f5
0041c087  cmp     dword ptr [ebp - 4], 0x2b
0041c08b  je      0x41c16d
0041c091  jmp     0x41c21c
0041c096  cmp     dword ptr [ebp - 4], 0x135
0041c09d  ja      0x41c0be
0041c09f  cmp     dword ptr [ebp - 4], 0x135
0041c0a6  je      0x41c139
0041c0ac  cmp     dword ptr [ebp - 4], 0x111
0041c0b3  je      0x41c182
0041c0b9  jmp     0x41c21c
0041c0be  cmp     dword ptr [ebp - 4], 0x30f
0041c0c5  ja      0x41c0e7
0041c0c7  cmp     dword ptr [ebp - 4], 0x30f
0041c0ce  je      0x41c0fa
0041c0d0  cmp     dword ptr [ebp - 4], 0x136
0041c0d7  je      0x41c154
0041c0d9  cmp     dword ptr [ebp - 4], 0x138
0041c0e0  je      0x41c120
0041c0e2  jmp     0x41c21c
0041c0e7  cmp     dword ptr [ebp - 4], 0x311
0041c0ee  je      0x41c10b
0041c0f0  jmp     0x41c21c
0041c0f5  jmp     0x41c220
0041c0fa  mov     ecx, dword ptr [ebp + 8]
0041c0fd  push    ecx
0041c0fe  call    0x47252b
0041c103  add     esp, 4
0041c106  jmp     0x41c220
0041c10b  mov     edx, dword ptr [ebp + 0x10]
0041c10e  push    edx
0041c10f  mov     eax, dword ptr [ebp + 8]
0041c112  push    eax
0041c113  call    0x47257e
0041c118  add     esp, 8
0041c11b  jmp     0x41c220
0041c120  push    0
0041c122  push    1
0041c124  mov     ecx, dword ptr [ebp + 0x14]
0041c127  push    ecx
0041c128  mov     edx, dword ptr [ebp + 0x10]
0041c12b  push    edx
0041c12c  call    0x47158b
0041c131  add     esp, 0x10
0041c134  jmp     0x41c220
0041c139  push    0
0041c13b  push    0
0041c13d  push    1
0041c13f  mov     eax, dword ptr [ebp + 0x14]
0041c142  push    eax
0041c143  mov     ecx, dword ptr [ebp + 0x10]
0041c146  push    ecx
0041c147  call    0x471981
0041c14c  add     esp, 0x14
0041c14f  jmp     0x41c220
0041c154  push    0
0041c156  push    1
0041c158  mov     edx, dword ptr [ebp + 0x14]
0041c15b  push    edx
0041c15c  mov     eax, dword ptr [ebp + 0x10]
0041c15f  push    eax
0041c160  call    0x47128b
0041c165  add     esp, 0x10
0041c168  jmp     0x41c220
0041c16d  push    0
0041c16f  push    1
0041c171  mov     ecx, dword ptr [ebp + 0x14]
0041c174  push    ecx
0041c175  call    0x471fde
0041c17a  add     esp, 0xc
0041c17d  jmp     0x41c220
0041c182  mov     edx, dword ptr [ebp + 0x10]
0041c185  and     edx, 0xffff
0041c18b  mov     dword ptr [ebp - 8], edx
0041c18e  mov     eax, dword ptr [ebp - 8]
0041c191  sub     eax, 0x403
0041c196  mov     dword ptr [ebp - 8], eax
0041c199  cmp     dword ptr [ebp - 8], 0x20
0041c19d  ja      0x41c21c
0041c19f  mov     edx, dword ptr [ebp - 8]
0041c1a2  xor     ecx, ecx
0041c1a4  mov     cl, byte ptr [edx + 0x41c23f]
0041c1aa  jmp     dword ptr [ecx*4 + 0x41c22b]
0041c1b1  push    1
0041c1b3  mov     eax, dword ptr [ebp + 8]
0041c1b6  push    eax
0041c1b7  call    dword ptr [0x4862d4] EndDialog
0041c1bd  mov     dword ptr [0x49773c], 0
0041c1c7  xor     eax, eax
0041c1c9  jmp     0x41c225
0041c1cb  push    1
0041c1cd  mov     ecx, dword ptr [ebp + 8]
0041c1d0  push    ecx
0041c1d1  call    dword ptr [0x4862d4] EndDialog
0041c1d7  mov     dword ptr [0x49773c], 1
0041c1e1  xor     eax, eax
0041c1e3  jmp     0x41c225
0041c1e5  push    1
0041c1e7  mov     edx, dword ptr [ebp + 8]
0041c1ea  push    edx
0041c1eb  call    dword ptr [0x4862d4] EndDialog
0041c1f1  mov     dword ptr [0x49773c], 2
0041c1fb  xor     eax, eax
0041c1fd  jmp     0x41c225
0041c1ff  push    1
0041c201  mov     eax, dword ptr [ebp + 8]
0041c204  push    eax
0041c205  call    dword ptr [0x4862d4] EndDialog
0041c20b  mov     dword ptr [0x49773c], 3
0041c215  mov     eax, 1
0041c21a  jmp     0x41c225
0041c21c  xor     eax, eax
0041c21e  jmp     0x41c225
0041c220  mov     eax, 1
0041c225  mov     esp, ebp
0041c227  pop     ebp
0041c228  ret     0x10
0040afec  push    0x48baf0
0040aff1  lea     ecx, [ebp - 0x114]
0040aff7  call    0x41fb35
0040affc  push    4
0040affe  push    0
0040b000  push    0x1abc0
0040b005  mov     ecx, 0x4aeb50
0040b00a  call    0x47fa40
0040b00f  push    eax
0040b010  mov     ecx, dword ptr [ebp - 0x118]
0040b016  mov     edx, dword ptr [ecx]
0040b018  add     edx, 8
0040b01b  push    edx
0040b01c  lea     ecx, [ebp - 0x114]
0040b022  call    0x41fc89
0040ab01  mov     eax, dword ptr [ebp - 0x1c]
0040ab04  xor     ecx, ecx
0040ab06  mov     cl, byte ptr [eax + 0x5a]
0040ab09  mov     edx, dword ptr [ebp - 0x1c]
0040ab0c  xor     eax, eax
0040ab0e  mov     al, byte ptr [edx + 0x59]
0040ab11  add     ecx, eax
0040ab13  mov     edx, dword ptr [ebp - 0x1c]
0040ab16  xor     eax, eax
0040ab18  mov     al, byte ptr [edx + 0x58]
0040ab1b  add     ecx, eax
0040ab1d  mov     dword ptr [ebp - 0x18], ecx
0040ab20  cmp     dword ptr [ebp - 0x18], 0
0040ab24  jle     0x40ac3e
0040ab2a  mov     ecx, dword ptr [ebp - 0x2c]
0040ab2d  call    0x409eec
0040ab32  and     eax, 0xffff
0040ab37  mov     dword ptr [ebp - 0x24], eax
0040ab3a  mov     dword ptr [ebp - 0x20], 0
0040ab41  jmp     0x40ab55
0040ab43  mov     ecx, dword ptr [ebp - 0x20]
0040ab46  add     ecx, 1
0040ab49  mov     dword ptr [ebp - 0x20], ecx
0040ab4c  mov     edx, dword ptr [ebp - 0x1c]
0040ab4f  add     edx, 4
0040ab52  mov     dword ptr [ebp - 0x1c], edx
0040ab55  mov     eax, dword ptr [ebp - 0x20]
0040ab58  cmp     eax, dword ptr [ebp - 0x24]
0040ab5b  jge     0x40ac37
0040ab61  mov     ecx, dword ptr [ebp - 0x1c]
0040ab64  xor     edx, edx
0040ab66  mov     dl, byte ptr [ecx + 2]
0040ab69  mov     eax, dword ptr [ebp - 0x1c]
0040ab6c  xor     ecx, ecx
0040ab6e  mov     cl, byte ptr [eax + 1]
0040ab71  add     edx, ecx
0040ab73  mov     eax, dword ptr [ebp - 0x1c]
0040ab76  xor     ecx, ecx
0040ab78  mov     cl, byte ptr [eax]
0040ab7a  add     edx, ecx
0040ab7c  mov     dword ptr [ebp - 0x28], edx
0040ab7f  mov     eax, dword ptr [ebp - 8]
0040ab82  and     eax, 0xff
0040ab87  imul    eax, dword ptr [ebp - 0x28]
0040ab8b  cdq     
0040ab8c  idiv    dword ptr [ebp - 0x18]
0040ab8f  cmp     eax, 0xff
0040ab94  jle     0x40ab9f
0040ab96  mov     dword ptr [ebp - 0x30], 0xff
0040ab9d  jmp     0x40abb2
0040ab9f  mov     eax, dword ptr [ebp - 8]
0040aba2  and     eax, 0xff
0040aba7  imul    eax, dword ptr [ebp - 0x28]
0040abab  cdq     
0040abac  idiv    dword ptr [ebp - 0x18]
0040abaf  mov     dword ptr [ebp - 0x30], eax
0040abb2  mov     edx, dword ptr [ebp - 0x1c]
0040abb5  mov     al, byte ptr [ebp - 0x30]
0040abb8  mov     byte ptr [edx + 2], al
0040abbb  mov     eax, dword ptr [ebp - 0xc]
0040abbe  and     eax, 0xff
0040abc3  imul    eax, dword ptr [ebp - 0x28]
0040abc7  cdq     
0040abc8  idiv    dword ptr [ebp - 0x18]
0040abcb  cmp     eax, 0xff
0040abd0  jle     0x40abdb
0040abd2  mov     dword ptr [ebp - 0x34], 0xff
0040abd9  jmp     0x40abee
0040abdb  mov     eax, dword ptr [ebp - 0xc]
0040abde  and     eax, 0xff
0040abe3  imul    eax, dword ptr [ebp - 0x28]
0040abe7  cdq     
0040abe8  idiv    dword ptr [ebp - 0x18]
0040abeb  mov     dword ptr [ebp - 0x34], eax
0040abee  mov     ecx, dword ptr [ebp - 0x1c]
0040abf1  mov     dl, byte ptr [ebp - 0x34]
0040abf4  mov     byte ptr [ecx + 1], dl
0040abf7  mov     eax, dword ptr [ebp - 4]
0040abfa  and     eax, 0xff
0040abff  imul    eax, dword ptr [ebp - 0x28]
0040ac03  cdq     
0040ac04  idiv    dword ptr [ebp - 0x18]
0040ac07  cmp     eax, 0xff
0040ac0c  jle     0x40ac17
0040ac0e  mov     dword ptr [ebp - 0x38], 0xff
0040ac15  jmp     0x40ac2a
0040ac17  mov     eax, dword ptr [ebp - 4]
0040ac1a  and     eax, 0xff
0040ac1f  imul    eax, dword ptr [ebp - 0x28]
0040ac23  cdq     
0040ac24  idiv    dword ptr [ebp - 0x18]
0040ac27  mov     dword ptr [ebp - 0x38], eax
0040ac2a  mov     eax, dword ptr [ebp - 0x1c]
0040ac2d  mov     cl, byte ptr [ebp - 0x38]
0040ac30  mov     byte ptr [eax], cl
0040ac32  jmp     0x40ab43
0040ac37  mov     eax, 1
0040ac3c  jmp     0x40ac7c
004710de  mov     ecx, dword ptr [ebp + 0xc]
004710e1  mov     dword ptr [ebp - 0x14], ecx
004710e4  push    -0x10
004710e6  mov     edx, dword ptr [ebp - 0x14]
004710e9  push    edx
004710ea  call    dword ptr [0x4863a0] GetWindowLongA
004710f0  and     eax, 0x40000000
004710f5  cmp     eax, 0x40000000
004710fa  jne     0x47110b
004710fc  mov     eax, dword ptr [ebp - 0x14]
004710ff  push    eax
00471100  call    dword ptr [0x48639c] GetParent
00471106  mov     dword ptr [ebp - 0x14], eax
00471109  jmp     0x4710e4
0047110b  mov     dword ptr [ebp - 0x1c], 0
00471112  mov     dword ptr [ebp - 0x18], 0
00471119  cmp     dword ptr [ebp + 0x1c], 0
0047111d  jne     0x47113d
0047111f  lea     ecx, [ebp - 0x1c]
00471122  push    ecx
00471123  mov     edx, dword ptr [ebp + 0xc]
00471126  push    edx
00471127  call    dword ptr [0x486320] ClientToScreen
0047112d  lea     eax, [ebp - 0x1c]
00471130  push    eax
00471131  mov     ecx, dword ptr [ebp - 0x14]
00471134  push    ecx
00471135  call    dword ptr [0x486264] ScreenToClient
0047113b  jmp     0x47114b
0047113d  mov     edx, dword ptr [ebp + 0x1c]
00471140  mov     eax, dword ptr [edx]
00471142  mov     ecx, dword ptr [edx + 4]
00471145  mov     dword ptr [ebp - 0x1c], eax
00471148  mov     dword ptr [ebp - 0x18], ecx
0047114b  cmp     dword ptr [ebp + 0x14], 0
0047114f  jne     0x471161
00471151  lea     edx, [ebp - 0x10]
00471154  push    edx
00471155  mov     eax, dword ptr [ebp + 0xc]
00471158  push    eax
00471159  call    dword ptr [0x4862ec] GetClientRect
0047115f  jmp     0x47117b
00471161  mov     ecx, dword ptr [ebp + 0x14]
00471164  mov     edx, dword ptr [ecx]
00471166  mov     dword ptr [ebp - 0x10], edx
00471169  mov     eax, dword ptr [ecx + 4]
0047116c  mov     dword ptr [ebp - 0xc], eax
0047116f  mov     edx, dword ptr [ecx + 8]
00471172  mov     dword ptr [ebp - 8], edx
00471175  mov     eax, dword ptr [ecx + 0xc]
00471178  mov     dword ptr [ebp - 4], eax
0040add4  mov     eax, dword ptr [ebp - 0x1c]
0040add7  cdq     
0040add8  mov     ecx, 0x30
0040addd  idiv    ecx
0040addf  mov     dword ptr [ebp - 0x1c], edx
0040ade2  cmp     dword ptr [ebp - 0x1c], 0
0040ade6  jge     0x40adf1
0040ade8  mov     edx, dword ptr [ebp - 0x1c]
0040adeb  add     edx, 0x30
0040adee  mov     dword ptr [ebp - 0x1c], edx
0040adf1  mov     eax, dword ptr [ebp - 0x18]
0040adf4  cdq     
0040adf5  mov     ecx, 0x30
0040adfa  idiv    ecx
0040adfc  mov     dword ptr [ebp - 0x18], edx
0040adff  cmp     dword ptr [ebp - 0x18], 0
0040ae03  jge     0x40ae0e
0040ae05  mov     edx, dword ptr [ebp - 0x18]
0040ae08  add     edx, 0x30
0040ae0b  mov     dword ptr [ebp - 0x18], edx
0040ae0e  mov     eax, dword ptr [ebp - 0x24]
0040ae11  mov     ecx, dword ptr [eax + 0x20]
0040ae14  push    ecx
0040ae15  mov     edx, dword ptr [0x492e24]
0040ae1b  push    edx
