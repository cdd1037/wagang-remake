004143c2  push    ebp
004143c3  mov     ebp, esp
004143c5  sub     esp, 0x30
004143c8  push    0x17
004143ca  mov     ecx, dword ptr [ebp + 8]
004143cd  call    0x4183f7
004143d2  mov     word ptr [ebp - 8], ax
004143d6  mov     eax, dword ptr [ebp - 8]
004143d9  and     eax, 0xffff
004143de  cmp     eax, 0x8000
004143e3  jne     0x4143ef
004143e5  mov     eax, 5
004143ea  jmp     0x4146d0
004143ef  push    0x49
004143f1  mov     ecx, dword ptr [ebp + 8]
004143f4  call    0x4183f7
004143f9  mov     word ptr [ebp - 0x10], ax
004143fd  mov     ecx, dword ptr [ebp - 0x10]
00414400  and     ecx, 0xffff
00414406  cmp     ecx, 0x8000
0041440c  jne     0x414418
0041440e  mov     eax, 5
00414413  jmp     0x4146d0
00414418  push    0x26
0041441a  mov     ecx, dword ptr [ebp + 8]
0041441d  call    0x4183f7
00414422  mov     word ptr [ebp - 0x18], ax
00414426  mov     edx, dword ptr [ebp - 0x18]
00414429  and     edx, 0xffff
0041442f  cmp     edx, 0x8000
00414435  jne     0x414441
00414437  mov     eax, 5
0041443c  jmp     0x4146d0
00414441  push    2
00414443  mov     ecx, dword ptr [ebp + 8]
00414446  call    0x4183f7
0041444b  mov     word ptr [ebp - 4], ax
0041444f  mov     eax, dword ptr [ebp - 4]
00414452  and     eax, 0xffff
00414457  cmp     eax, 0x8000
0041445c  jne     0x414468
0041445e  mov     eax, 5
00414463  jmp     0x4146d0
00414468  mov     ecx, dword ptr [ebp - 8]
0041446b  and     ecx, 0xffff
00414471  cmp     ecx, 0xffff
00414477  je      0x414487
00414479  mov     edx, dword ptr [ebp - 8]
0041447c  and     edx, 0xffff
00414482  cmp     edx, 0x68
00414485  jl      0x41448e
00414487  xor     eax, eax
00414489  jmp     0x4146d0
0041448e  mov     eax, dword ptr [ebp - 0x10]
00414491  and     eax, 0xffff
00414496  cmp     eax, 0xffff
0041449b  jne     0x4144a3
0041449d  mov     word ptr [ebp - 0x10], 0
004144a3  mov     ecx, dword ptr [ebp - 0x18]
004144a6  and     ecx, 0xffff
004144ac  cmp     ecx, 0xffff
004144b2  jne     0x4144ba
004144b4  mov     word ptr [ebp - 0x18], 0
004144ba  mov     edx, dword ptr [ebp - 8]
004144bd  and     edx, 0xffff
004144c3  mov     dword ptr [ebp - 0xc], edx
004144c6  mov     al, byte ptr [ebp - 0x10]
004144c9  mov     byte ptr [ebp - 0x14], al
004144cc  call    0x40c14f
004144d1  mov     byte ptr [ebp - 0x1c], al
004144d4  mov     ecx, dword ptr [ebp - 0xc]
004144d7  imul    ecx, ecx, 0x19
004144da  add     ecx, 0x4a1140
004144e0  mov     dword ptr [ebp - 0x30], ecx
004144e3  call    0x40c74c
004144e8  test    eax, eax
004144ea  je      0x414581
004144f0  mov     ecx, dword ptr [ebp - 0x10]
004144f3  and     ecx, 0xffff
004144f9  test    ecx, ecx
004144fb  jne     0x414581
00414501  mov     ecx, dword ptr [ebp - 0x30]
00414504  nop     
00414505  nop     
00414506  nop     
00414507  nop     
00414508  nop     
00414509  nop     
0041450a  call    0x40c76e
0041450f  test    eax, eax
00414511  je      0x414554
00414513  mov     eax, dword ptr [ebp - 0x1c]
00414516  and     eax, 0xff
0041451b  cdq     
0041451c  and     edx, 3
0041451f  add     edx, eax
00414521  call    0x40917e
00414526  inc     eax
00414527  cmp     eax, 0xa
0041452a  jbe     0x414535
0041452c  mov     dword ptr [ebp - 0x28], 0xa
00414533  jmp     0x41454c
00414535  mov     eax, dword ptr [ebp - 0x1c]
00414538  and     eax, 0xff
0041453d  cdq     
0041453e  and     edx, 3
00414541  add     edx, eax
00414543  call    0x40917e
00414548  inc     eax
00414549  mov     dword ptr [ebp - 0x28], eax
0041454c  mov     dl, byte ptr [ebp - 0x28]
0041454f  mov     byte ptr [ebp - 0x14], dl
00414552  jmp     0x414581
00414554  mov     eax, dword ptr [ebp - 0x1c]
00414557  and     eax, 0xff
0041455c  cmp     eax, 0x30
0041455f  jb      0x414567
00414561  mov     byte ptr [ebp - 0x14], 3
00414565  jmp     0x414581
00414567  mov     eax, dword ptr [ebp - 0x1c]
0041456a  and     eax, 0xff
0041456f  xor     edx, edx
00414571  mov     ecx, 0x12
00414576  div     ecx
00414578  call    0x427037
0041457d  inc     edx
0041457e  mov     byte ptr [ebp - 0x14], dl
00414581  call    0x40b922
00414586  test    eax, eax
00414588  je      0x4145b4
0041458a  push    1
0041458c  mov     edx, dword ptr [ebp - 4]
0041458f  and     edx, 0xffff
00414595  push    edx
00414596  mov     eax, dword ptr [ebp - 0x18]
00414599  and     eax, 0xffff
0041459e  push    eax
0041459f  push    dword ptr [ebp - 0x14]
004145a2  push    dword ptr [ebp - 0xc]
004145a5  mov     ecx, 0x4b5df0
004145aa  call    0x45991b
004145af  jmp     0x414653
004145b4  push    dword ptr [ebp - 0xc]
004145b7  call    0x40beb8
004145bc  add     esp, 4
004145bf  push    eax
004145c0  push    0x48b3b8
004145c5  push    2
004145c7  call    0x42f699
004145cc  add     esp, 0xc
004145cf  mov     ecx, dword ptr [ebp - 0x30]
004145d2  call    0x40c6ea
004145d7  cmp     al, 3
004145d9  jne     0x4145ef
004145db  push    0
004145dd  push    dword ptr [ebp - 0xc]
004145e0  mov     ecx, 0x4b0770
004145e5  call    0x40da45
004145ea  jmp     0x414653
004145ef  mov     ecx, dword ptr [ebp - 0x30]
004145f2  call    0x40c76e
004145f7  neg     eax
004145f9  sbb     eax, eax
004145fb  and     eax, 7
004145fe  add     eax, 3
00414601  mov     byte ptr [ebp - 0x20], al
00414604  mov     byte ptr [ebp - 0x24], 0
00414608  movzx   edx, byte ptr [ebp - 0x14]
0041460c  movzx   eax, byte ptr [ebp - 0x20]
00414610  cmp     edx, eax
00414612  jl      0x41461e
00414614  mov     cl, byte ptr [ebp - 0x20]
00414617  mov     byte ptr [ebp - 0x14], cl
0041461a  mov     byte ptr [ebp - 0x24], 0xff
0041461e  mov     ecx, dword ptr [ebp - 0x30]
00414621  call    0x40c6ea
00414626  cmp     al, 2
00414628  jne     0x414634
0041462a  mov     byte ptr [ebp - 0x29], 0xff
0041462e  mov     byte ptr [ebp - 0x2a], 0xff
00414632  jmp     0x414640
00414634  mov     dl, byte ptr [ebp - 0x24]
00414637  mov     byte ptr [ebp - 0x29], dl
0041463a  mov     al, byte ptr [ebp - 0x14]
0041463d  mov     byte ptr [ebp - 0x2a], al
00414640  push    dword ptr [ebp - 0x29]
00414643  push    dword ptr [ebp - 0x2a]
00414646  push    dword ptr [ebp - 0xc]
00414649  mov     ecx, 0x4b0770
0041464e  call    0x40d79c
00414653  mov     ecx, dword ptr [ebp - 0x30]
00414656  call    0x40c6ea
0041465b  cmp     al, 3
0041465d  jne     0x4146ae
0041465f  push    dword ptr [ebp - 0xc]
00414662  mov     ecx, 0x4b0770
00414667  call    0x40dad3
0041466c  test    ecx, ecx
0041466e  jne     0x4146ae
00414670  push    dword ptr [ebp - 0xc]
00414673  call    0x40beb8
00414678  add     esp, 4
0041467b  push    eax
0041467c  push    0x48cc50
00414681  push    0
00414683  call    0x42f699
00414688  add     esp, 0xc
0041468b  jmp     0x4146ae
004146ae  mov     ecx, dword ptr [ebp - 0x30]
004146b1  call    0x409600
004146b6  test    eax, eax
004146b8  je      0x4146cb
004146ba  push    1
004146bc  mov     ecx, dword ptr [ebp - 0xc]
004146bf  add     ecx, 3
004146c2  push    ecx
004146c3  call    0x41a1b0
004146c8  add     esp, 8
004146cb  mov     eax, 1
004146d0  mov     esp, ebp
004146d2  pop     ebp
004146d3  ret     
004146d4  push    ebp
0045991b  push    ebp
0045991c  mov     ebp, esp
0045991e  push    -1
00459920  push    0x4856c4
00459925  mov     eax, dword ptr fs:[0]
0045992b  push    eax
0045992c  mov     dword ptr fs:[0], esp
00459933  sub     esp, 0xa30
00459939  mov     dword ptr [ebp - 0xa38], ecx
0045993f  mov     dword ptr [ebp - 0x114], 0xffff
00459949  lea     ecx, [ebp - 0x110]
0045994f  call    0x4032b0
00459954  mov     dword ptr [ebp - 4], 0
0045995b  cmp     dword ptr [ebp + 0x10], 0
0045995f  je      0x459c14
00459965  cmp     dword ptr [ebp + 0x14], 0x200
0045996c  jae     0x459a28
00459972  mov     byte ptr [ebp - 0x118], 0
00459979  jmp     0x459989
0045997b  mov     al, byte ptr [ebp - 0x118]
00459981  add     al, 1
00459983  mov     byte ptr [ebp - 0x118], al
00459989  mov     ecx, dword ptr [ebp - 0x118]
0045998f  and     ecx, 0xff
00459995  cmp     ecx, 0x73
00459998  jge     0x459a26
0045999e  mov     ecx, dword ptr [ebp - 0x118]
004599a4  and     ecx, 0xff
004599aa  imul    ecx, ecx, 0x24
004599ad  add     ecx, 0x4b2c50
004599b3  call    0x45f670
004599b8  cmp     eax, dword ptr [ebp + 0x14]
004599bb  jne     0x459a21
004599bd  mov     ecx, dword ptr [ebp - 0x118]
004599c3  and     ecx, 0xff
004599c9  imul    ecx, ecx, 0x24
004599cc  add     ecx, 0x4b2c50
004599d2  call    0x418c90
004599d7  and     eax, 0xff
004599dc  cmp     eax, 2
004599df  jne     0x459a21
004599e1  mov     ecx, dword ptr [ebp - 0x118]
004599e7  and     ecx, 0xff
004599ed  imul    ecx, ecx, 0x24
004599f0  add     ecx, 0x4b2c50
004599f6  call    0x472c90
004599fb  test    eax, eax
004599fd  jbe     0x459a21
004599ff  mov     ecx, dword ptr [ebp - 0x118]
00459a05  and     ecx, 0xff
00459a0b  imul    ecx, ecx, 0x24
00459a0e  add     ecx, 0x4b2c50
00459a14  call    0x45f670
00459a19  mov     dword ptr [ebp - 0x114], eax
00459a1f  jmp     0x459a26
00459a21  jmp     0x45997b
00459a26  jmp     0x459a67
00459a28  cmp     dword ptr [ebp + 0x14], 0x400
00459a2f  jb      0x459a67
00459a31  cmp     dword ptr [ebp + 0x14], 0x403
00459a38  ja      0x459a67
00459a3a  cmp     dword ptr [ebp + 0x14], 0x403
00459a41  jne     0x459a56
00459a43  mov     ecx, dword ptr [ebp - 0xa38]
00459a49  call    0x4560f0
00459a4e  mov     dword ptr [ebp - 0x114], eax
00459a54  jmp     0x459a67
00459a56  mov     ecx, dword ptr [ebp - 0xa38]
00459a5c  call    0x45602b
00459a61  mov     dword ptr [ebp - 0x114], eax
00459a67  cmp     dword ptr [ebp - 0x114], 0xffff
00459a71  je      0x459c14
00459a77  push    0
00459a79  push    0
00459a7b  push    1
00459a7d  mov     edx, dword ptr [ebp - 0x114]
00459a83  push    edx
00459a84  mov     ecx, dword ptr [ebp - 0xa38]
00459a8a  call    0x45778f
00459a8f  mov     ecx, dword ptr [ebp - 0x114]
00459a95  imul    ecx, ecx, 0x48
00459a98  add     ecx, dword ptr [0x4d0048]
00459a9e  call    0x477adc
00459aa3  mov     byte ptr [ebp - 0x118], al
00459aa9  mov     ecx, dword ptr [ebp - 0x118]
00459aaf  and     ecx, 0xff
00459ab5  imul    ecx, ecx, 0x24
00459ab8  add     ecx, 0x4b2c50
00459abe  call    0x403360
00459ac3  mov     ax, word ptr [eax]
00459ac6  push    eax
00459ac7  call    0x44fa7e
00459acc  add     esp, 4
00459acf  mov     dword ptr [ebp - 0xa34], eax
00459ad5  mov     dword ptr [ebp - 0xa30], edx
00459adb  mov     ecx, dword ptr [ebp - 0xa34]
00459ae1  mov     dword ptr [ebp - 0x120], ecx
00459ae7  mov     edx, dword ptr [ebp - 0xa30]
00459aed  mov     dword ptr [ebp - 0x11c], edx
00459af3  lea     eax, [ebp - 0xa20]
00459af9  push    eax
00459afa  push    0x30
00459afc  push    0x30
00459afe  mov     ecx, dword ptr [ebp - 0x11c]
00459b04  push    ecx
00459b05  mov     edx, dword ptr [ebp - 0x120]
00459b0b  push    edx
00459b0c  call    0x47e251
00459b11  add     esp, 0x14
00459b14  push    0x48bbf0
00459b19  lea     ecx, [ebp - 0x110]
00459b1f  call    0x41fb35
00459b24  push    4
00459b26  push    0
00459b28  push    0x6900
00459b2d  mov     ecx, 0x4ae4c8
00459b32  call    0x47fa40
00459b37  push    eax
00459b38  mov     eax, dword ptr [ebp + 8]
00459b3b  push    eax
00459b3c  lea     ecx, [ebp - 0x110]
00459b42  call    0x41fc89
00459b47  lea     ecx, [ebp - 0x110]
00459b4d  call    0x4192c5
00459b52  push    1
00459b54  push    0xe
00459b56  mov     ecx, 0x4b69b0
00459b5b  call    0x47467a
00459b60  mov     dword ptr [ebp - 0xa24], 0
00459b6a  jmp     0x459b7b
00459b6c  mov     ecx, dword ptr [ebp - 0xa24]
00459b72  add     ecx, 1
00459b75  mov     dword ptr [ebp - 0xa24], ecx
00459b7b  cmp     dword ptr [ebp - 0xa24], 8
00459b82  jae     0x459c03
00459b84  call    0x41e5db
00459b89  push    4
00459b8b  lea     edx, [ebp - 0xa20]
00459b91  push    edx
00459b92  push    0x30
00459b94  push    0x30
00459b96  mov     eax, dword ptr [ebp - 0x11c]
00459b9c  push    eax
00459b9d  mov     ecx, dword ptr [ebp - 0x120]
00459ba3  push    ecx
00459ba4  call    0x451913
00459ba9  add     esp, 0x18
00459bac  push    4
00459bae  push    4
00459bb0  push    0
00459bb2  push    0x6900
00459bb7  mov     ecx, 0x4ae4c8
00459bbc  call    0x47fa40
00459bc1  push    eax
00459bc2  push    0x20
00459bc4  push    0x20
00459bc6  mov     edx, dword ptr [ebp - 0x11c]
00459bcc  add     edx, 7
00459bcf  sub     edx, dword ptr [ebp - 0xa24]
00459bd5  push    edx
00459bd6  mov     eax, dword ptr [ebp - 0x120]
00459bdc  add     eax, 8
00459bdf  push    eax
00459be0  call    0x451913
00459be5  add     esp, 0x18
00459be8  push    1
00459bea  mov     ecx, 0x4b1b18
00459bef  call    0x403340
00459bf4  call    0x42c4e0
00459bf9  call    0x41e5f6
00459bfe  jmp     0x459b6c
00459c03  push    5
00459c05  mov     ecx, 0x4b1b18
00459c0a  call    0x403340
00459c0f  call    0x42c4e0
00459c14  cmp     dword ptr [ebp + 0x18], 0
00459c18  je      0x459c36
00459c1a  mov     ecx, dword ptr [ebp + 8]
00459c1d  push    ecx
00459c1e  call    0x40beb8
00459c23  add     esp, 4
00459c26  push    eax
00459c27  push    0x48e39c
00459c2c  push    2
00459c2e  call    0x42f699
00459c33  add     esp, 0xc
00459c36  mov     ecx, dword ptr [ebp + 8]
00459c39  imul    ecx, ecx, 0x19
00459c3c  add     ecx, 0x4a1140
00459c42  call    0x40c6ea
00459c47  cmp     al, 3
00459c49  jne     0x459c64
00459c4b  nop     
00459c4c  nop     
00459c4d  nop     
00459c4e  nop     
00459c4f  push    0
00459c51  mov     dl, byte ptr [ebp + 8]
00459c54  push    edx
00459c55  mov     ecx, 0x4b0770
00459c5a  call    0x40da45
00459c5f  jmp     0x459d2d
00459c64  mov     ecx, dword ptr [ebp + 8]
00459c67  imul    ecx, ecx, 0x19
00459c6a  add     ecx, 0x4a1140
00459c70  call    0x40c76e
00459c75  neg     eax
00459c77  sbb     eax, eax
00459c79  and     eax, 7
00459c7c  add     eax, 3
00459c7f  mov     byte ptr [ebp - 0xa28], al
00459c85  mov     byte ptr [ebp - 0xa2c], 0
00459c8c  mov     eax, dword ptr [ebp + 0xc]
00459c8f  and     eax, 0xff
00459c94  mov     ecx, dword ptr [ebp - 0xa28]
00459c9a  and     ecx, 0xff
00459ca0  cmp     eax, ecx
00459ca2  jl      0x459cb4
00459ca4  mov     dl, byte ptr [ebp - 0xa28]
00459caa  mov     byte ptr [ebp + 0xc], dl
00459cad  mov     byte ptr [ebp - 0xa2c], 0xff
00459cb4  mov     ecx, dword ptr [ebp + 8]
00459cb7  imul    ecx, ecx, 0x19
00459cba  add     ecx, 0x4a1140
00459cc0  call    0x40c6ea
00459cc5  and     eax, 0xff
00459cca  cmp     eax, 2
00459ccd  jne     0x459cd8
00459ccf  mov     byte ptr [ebp - 0xa39], 0xff
00459cd6  jmp     0x459ce4
00459cd8  mov     al, byte ptr [ebp - 0xa2c]
00459cde  mov     byte ptr [ebp - 0xa39], al
00459ce4  mov     ecx, dword ptr [ebp + 8]
00459ce7  imul    ecx, ecx, 0x19
00459cea  add     ecx, 0x4a1140
00459cf0  call    0x40c6ea
00459cf5  and     eax, 0xff
00459cfa  cmp     eax, 2
00459cfd  jne     0x459d08
00459cff  mov     byte ptr [ebp - 0xa3a], 0xff
00459d06  jmp     0x459d11
00459d08  mov     cl, byte ptr [ebp + 0xc]
00459d0b  mov     byte ptr [ebp - 0xa3a], cl
00459d11  mov     dl, byte ptr [ebp - 0xa39]
00459d17  push    edx
00459d18  mov     al, byte ptr [ebp - 0xa3a]
00459d1e  push    eax
00459d1f  mov     cl, byte ptr [ebp + 8]
00459d22  push    ecx
00459d23  mov     ecx, 0x4b0770
00459d28  call    0x40d79c
00459d2d  cmp     dword ptr [ebp + 0x10], 0
00459d31  je      0x459d69
00459d33  cmp     dword ptr [ebp - 0x114], 0xffff
00459d3d  je      0x459d69
00459d3f  mov     ecx, dword ptr [ebp - 0x114]
00459d45  imul    ecx, ecx, 0x48
00459d48  add     ecx, dword ptr [0x4d0048]
00459d4e  call    0x477adc
00459d53  mov     cl, al
00459d55  and     ecx, 0xff
00459d5b  imul    ecx, ecx, 0x24
00459d5e  add     ecx, 0x4b2c50
00459d64  call    0x43fcc9
00459d69  mov     dword ptr [ebp - 4], 0xffffffff
00459d70  lea     ecx, [ebp - 0x110]
00459d76  call    0x4032d0
00459d7b  mov     ecx, dword ptr [ebp - 0xc]
00459d7e  mov     dword ptr fs:[0], ecx
00459d85  mov     esp, ebp
00459d87  pop     ebp
00459d88  ret     0x14
0040c14f  push    ebp
0040c150  mov     ebp, esp
0040c152  sub     esp, 0x7c
0040c155  mov     dword ptr [ebp - 4], 0
0040c15c  mov     dword ptr [ebp - 8], 0
0040c163  mov     dword ptr [ebp - 0x74], 0
0040c16a  jmp     0x40c175
0040c16c  mov     eax, dword ptr [ebp - 0x74]
0040c16f  add     eax, 1
0040c172  mov     dword ptr [ebp - 0x74], eax
0040c175  cmp     dword ptr [ebp - 0x74], 0x1a
0040c179  jae     0x40c1b3
0040c17b  mov     ecx, dword ptr [ebp - 0x74]
0040c17e  push    ecx
0040c17f  call    0x41a190
0040c184  add     esp, 4
0040c187  test    eax, eax
0040c189  je      0x40c1b1
0040c18b  push    dword ptr [ebp - 0x74]
0040c18e  call    0x407bb3
0040c193  nop     
0040c194  nop     
0040c195  nop     
0040c196  nop     
0040c197  call    0x4065d0
0040c19c  and     eax, 0xff
0040c1a1  mov     edx, dword ptr [ebp - 8]
0040c1a4  mov     dword ptr [ebp + edx*4 - 0x70], eax
0040c1a8  mov     eax, dword ptr [ebp - 8]
0040c1ab  add     eax, 1
0040c1ae  mov     dword ptr [ebp - 8], eax
0040c1b1  jmp     0x40c16c
0040c1b3  mov     dword ptr [ebp - 0x74], 0
0040c1ba  jmp     0x40c1c5
0040c1bc  mov     ecx, dword ptr [ebp - 0x74]
0040c1bf  add     ecx, 1
0040c1c2  mov     dword ptr [ebp - 0x74], ecx
0040c1c5  mov     edx, dword ptr [ebp - 0x74]
0040c1c8  cmp     edx, dword ptr [ebp - 8]
0040c1cb  jae     0x40c220
0040c1cd  mov     dword ptr [ebp - 0x78], 0
0040c1d4  jmp     0x40c1df
0040c1d6  mov     eax, dword ptr [ebp - 0x78]
0040c1d9  add     eax, 1
0040c1dc  mov     dword ptr [ebp - 0x78], eax
0040c1df  mov     ecx, dword ptr [ebp - 8]
0040c1e2  sub     ecx, 1
0040c1e5  cmp     dword ptr [ebp - 0x78], ecx
0040c1e8  jae     0x40c21e
0040c1ea  mov     edx, dword ptr [ebp - 0x78]
0040c1ed  mov     eax, dword ptr [ebp - 0x78]
0040c1f0  mov     ecx, dword ptr [ebp + edx*4 - 0x70]
0040c1f4  cmp     ecx, dword ptr [ebp + eax*4 - 0x6c]
0040c1f8  jae     0x40c21c
0040c1fa  mov     edx, dword ptr [ebp - 0x78]
0040c1fd  mov     eax, dword ptr [ebp + edx*4 - 0x70]
0040c201  mov     dword ptr [ebp - 0x7c], eax
0040c204  mov     ecx, dword ptr [ebp - 0x78]
0040c207  mov     edx, dword ptr [ebp - 0x78]
0040c20a  mov     eax, dword ptr [ebp + edx*4 - 0x6c]
0040c20e  mov     dword ptr [ebp + ecx*4 - 0x70], eax
0040c212  mov     ecx, dword ptr [ebp - 0x78]
0040c215  mov     edx, dword ptr [ebp - 0x7c]
0040c218  mov     dword ptr [ebp + ecx*4 - 0x6c], edx
0040c21c  jmp     0x40c1d6
0040c21e  jmp     0x40c1bc
0040c220  mov     dword ptr [ebp - 0x74], 0
0040c227  jmp     0x40c232
0040c229  mov     eax, dword ptr [ebp - 0x74]
0040c22c  add     eax, 1
0040c22f  mov     dword ptr [ebp - 0x74], eax
0040c232  mov     ecx, dword ptr [ebp - 0x74]
0040c235  cmp     ecx, dword ptr [ebp - 8]
0040c238  jae     0x40c24f
0040c23a  cmp     dword ptr [ebp - 0x74], 0xf
0040c23e  jae     0x40c24f
0040c240  mov     edx, dword ptr [ebp - 0x74]
0040c243  mov     eax, dword ptr [ebp - 4]
0040c246  add     eax, dword ptr [ebp + edx*4 - 0x70]
0040c24a  mov     dword ptr [ebp - 4], eax
0040c24d  jmp     0x40c229
0040c24f  cmp     dword ptr [ebp - 0x74], 0
0040c253  je      0x40c27e
0040c255  mov     eax, dword ptr [ebp - 4]
0040c258  xor     edx, edx
0040c25a  div     dword ptr [ebp - 0x74]
0040c25d  cmp     eax, 1
0040c260  jbe     0x40c26f
0040c262  mov     eax, dword ptr [ebp - 4]
0040c265  xor     edx, edx
0040c267  div     dword ptr [ebp - 0x74]
0040c26a  mov     dword ptr [ebp - 0x7c], eax
0040c26d  jmp     0x40c276
0040c26f  mov     dword ptr [ebp - 0x7c], 1
0040c276  mov     ecx, dword ptr [ebp - 0x7c]
0040c279  mov     dword ptr [ebp - 4], ecx
0040c27c  jmp     0x40c285
0040c27e  mov     dword ptr [ebp - 4], 1
0040c285  mov     al, byte ptr [ebp - 4]
0040c288  mov     esp, ebp
0040c28a  pop     ebp
0040c28b  ret     
0040917e  push    ebp
0040917f  mov     ebp, esp
00409181  mov     eax, edx
00409183  xor     edx, edx
00409185  xor     ecx, ecx
00409187  mov     cl, 7
00409189  div     ecx
0040918b  mov     edx, eax
0040918d  mov     esp, ebp
0040918f  pop     ebp
00409190  ret     
00427037  push    ebp
00427038  mov     ebp, esp
0042703a  mov     eax, edx
0042703c  xor     edx, edx
0042703e  xor     ecx, ecx
00427040  mov     cl, 6
00427042  div     ecx
00427044  mov     edx, eax
00427046  mov     esp, ebp
00427048  pop     ebp
00416319  push    ebp
0041631a  mov     ebp, esp
0041631c  sub     esp, 0x1c
0041631f  push    2
00416321  mov     ecx, dword ptr [ebp + 8]
00416324  call    0x4183f7
00416329  mov     word ptr [ebp - 8], ax
0041632d  mov     eax, dword ptr [ebp - 8]
00416330  and     eax, 0xffff
00416335  cmp     eax, 0x8000
0041633a  jne     0x416346
0041633c  mov     eax, 5
00416341  jmp     0x4166e7
00416346  push    0x3b
00416348  mov     ecx, dword ptr [ebp + 8]
0041634b  call    0x4183f7
00416350  mov     word ptr [ebp - 0xc], ax
00416354  mov     ecx, dword ptr [ebp - 0xc]
00416357  and     ecx, 0xffff
0041635d  cmp     ecx, 0x8000
00416363  jne     0x41636f
00416365  mov     eax, 5
0041636a  jmp     0x4166e7
0041636f  push    0x49
00416371  mov     ecx, dword ptr [ebp + 8]
00416374  call    0x4183f7
00416379  mov     word ptr [ebp - 4], ax
0041637d  mov     edx, dword ptr [ebp - 4]
00416380  and     edx, 0xffff
00416386  cmp     edx, 0x8000
0041638c  jne     0x416398
0041638e  mov     eax, 5
00416393  jmp     0x4166e7
00416398  push    0x3c
0041639a  mov     ecx, dword ptr [ebp + 8]
0041639d  call    0x4183f7
004163a2  mov     word ptr [ebp - 0x14], ax
004163a6  mov     eax, dword ptr [ebp - 0x14]
004163a9  and     eax, 0xffff
004163ae  cmp     eax, 0x8000
004163b3  jne     0x4163bf
004163b5  mov     eax, 5
004163ba  jmp     0x4166e7
004163bf  push    0x49
004163c1  mov     ecx, dword ptr [ebp + 8]
004163c4  call    0x4183f7
004163c9  mov     word ptr [ebp - 0x18], ax
004163cd  mov     ecx, dword ptr [ebp - 0x18]
004163d0  and     ecx, 0xffff
004163d6  cmp     ecx, 0x8000
004163dc  jne     0x4163e8
004163de  mov     eax, 5
004163e3  jmp     0x4166e7
004163e8  push    0x3d
004163ea  mov     ecx, dword ptr [ebp + 8]
004163ed  call    0x4183f7
004163f2  mov     word ptr [ebp - 0x10], ax
004163f6  mov     edx, dword ptr [ebp - 0x10]
004163f9  and     edx, 0xffff
004163ff  cmp     edx, 0x8000
00416405  jne     0x416411
00416407  mov     eax, 5
0041640c  jmp     0x4166e7
00416411  mov     eax, dword ptr [ebp - 8]
00416414  and     eax, 0xffff
00416419  cmp     eax, 0xffff
0041641e  je      0x416431
00416420  mov     ecx, dword ptr [ebp - 8]
00416423  and     ecx, 0xffff
00416429  cmp     ecx, 0x400
0041642f  jl      0x416438
00416431  xor     eax, eax
00416433  jmp     0x4166e7
00416438  mov     edx, dword ptr [ebp - 0xc]
0041643b  and     edx, 0xffff
00416441  cmp     edx, 0xffff
00416447  jne     0x41644f
00416449  mov     word ptr [ebp - 0xc], 0
0041644f  mov     eax, dword ptr [ebp - 0x14]
00416452  and     eax, 0xffff
00416457  cmp     eax, 0xffff
0041645c  jne     0x416464
0041645e  mov     word ptr [ebp - 0x14], 0
00416464  mov     ecx, dword ptr [ebp - 0x10]
00416467  and     ecx, 0xffff
0041646d  cmp     ecx, 0xffff
00416473  jne     0x41647b
00416475  mov     word ptr [ebp - 0x10], 0
0041647b  mov     edx, dword ptr [ebp - 4]
0041647e  and     edx, 0xffff
00416484  cmp     edx, 0xffff
0041648a  jne     0x416492
0041648c  mov     word ptr [ebp - 4], 0
00416492  mov     eax, dword ptr [ebp - 0x18]
00416495  and     eax, 0xffff
0041649a  cmp     eax, 0xffff
0041649f  jne     0x4164a7
004164a1  mov     word ptr [ebp - 0x18], 0
004164a7  call    0x40b922
004164ac  test    eax, eax
004164ae  jne     0x4165cf
004164b4  mov     ecx, dword ptr [ebp - 0xc]
004164b7  and     ecx, 0xffff
004164bd  test    ecx, ecx
004164bf  je      0x416511
004164c1  mov     edx, dword ptr [ebp - 0xc]
004164c4  and     edx, 0xffff
004164ca  cmp     edx, 1
004164cd  jne     0x4164ea
004164cf  push    0
004164d1  movzx   ecx, word ptr [ebp - 8]
004164d5  push    ecx
004164d6  call    0x407bb3
004164db  nop     
004164dc  nop     
004164dd  nop     
004164de  nop     
004164df  nop     
004164e0  nop     
004164e1  nop     
004164e2  nop     
004164e3  call    0x407dc4
004164e8  jmp     0x416511
004164ea  mov     al, byte ptr [ebp - 4]
004164ed  push    eax
004164ee  mov     ecx, dword ptr [ebp - 0xc]
004164f1  and     ecx, 0xffff
004164f7  push    ecx
004164f8  push    0
004164fa  movzx   ecx, word ptr [ebp - 8]
004164fe  push    ecx
004164ff  call    0x407bb3
00416504  nop     
00416505  nop     
00416506  nop     
00416507  nop     
00416508  nop     
00416509  nop     
0041650a  nop     
0041650b  nop     
0041650c  call    0x407dec
00416511  mov     edx, dword ptr [ebp - 0x14]
00416514  and     edx, 0xffff
0041651a  test    edx, edx
0041651c  je      0x41656d
0041651e  mov     eax, dword ptr [ebp - 0xc]
00416521  and     eax, 0xffff
00416526  cmp     eax, 1
00416529  jne     0x416546
0041652b  push    1
0041652d  movzx   ecx, word ptr [ebp - 8]
00416531  push    ecx
00416532  call    0x407bb3
00416537  nop     
00416538  nop     
00416539  nop     
0041653a  nop     
0041653b  nop     
0041653c  nop     
0041653d  nop     
0041653e  nop     
0041653f  call    0x407dc4
00416544  jmp     0x41656d
00416546  mov     cl, byte ptr [ebp - 0x18]
00416549  push    ecx
0041654a  mov     edx, dword ptr [ebp - 0x14]
0041654d  and     edx, 0xffff
00416553  push    edx
00416554  push    1
00416556  movzx   ecx, word ptr [ebp - 8]
0041655a  push    ecx
0041655b  call    0x407bb3
00416560  nop     
00416561  nop     
00416562  nop     
00416563  nop     
00416564  nop     
00416565  nop     
00416566  nop     
00416567  nop     
00416568  call    0x407dec
0041656d  mov     eax, dword ptr [ebp - 0x10]
00416570  and     eax, 0xffff
00416575  test    eax, eax
00416577  je      0x4165ca
00416579  mov     ecx, dword ptr [ebp - 0xc]
0041657c  and     ecx, 0xffff
00416582  cmp     ecx, 1
00416585  jne     0x4165a2
00416587  push    2
00416589  movzx   ecx, word ptr [ebp - 8]
0041658d  push    ecx
0041658e  call    0x407bb3
00416593  nop     
00416594  nop     
00416595  nop     
00416596  nop     
00416597  nop     
00416598  nop     
00416599  nop     
0041659a  nop     
0041659b  call    0x407dc4
004165a0  jmp     0x4165ca
004165a2  push    0xff
004165a7  mov     edx, dword ptr [ebp - 0x10]
004165aa  and     edx, 0xffff
004165b0  push    edx
004165b1  push    2
004165b3  movzx   ecx, word ptr [ebp - 8]
004165b7  push    ecx
004165b8  call    0x407bb3
004165bd  nop     
004165be  nop     
004165bf  nop     
004165c0  nop     
004165c1  nop     
004165c2  nop     
004165c3  nop     
004165c4  nop     
004165c5  call    0x407dec
004165ca  jmp     0x4166e2
004165cf  mov     byte ptr [ebp - 0x1c], 0
004165d3  jmp     0x4165dd
004165d5  mov     al, byte ptr [ebp - 0x1c]
004165d8  add     al, 1
004165da  mov     byte ptr [ebp - 0x1c], al
004165dd  mov     ecx, dword ptr [ebp - 0x1c]
004165e0  and     ecx, 0xff
004165e6  cmp     ecx, 0x73
004165e9  jge     0x416647
004165eb  mov     ecx, dword ptr [ebp - 0x1c]
004165ee  and     ecx, 0xff
004165f4  imul    ecx, ecx, 0x24
004165f7  add     ecx, 0x4b2c50
004165fd  call    0x418c90
00416602  and     eax, 0xff
00416607  test    eax, eax
00416609  je      0x416631
0041660b  mov     ecx, dword ptr [ebp - 0x1c]
0041660e  and     ecx, 0xff
00416614  imul    ecx, ecx, 0x24
00416617  add     ecx, 0x4b2c50
0041661d  call    0x45f670
00416622  mov     edx, dword ptr [ebp - 8]
00416625  and     edx, 0xffff
0041662b  cmp     eax, edx
0041662d  jne     0x416631
0041662f  jmp     0x416647
00416631  mov     eax, dword ptr [ebp - 0x1c]
00416634  and     eax, 0xff
00416639  cmp     eax, 0x72
0041663c  jne     0x416645
0041663e  xor     eax, eax
00416640  jmp     0x4166e7
00416645  jmp     0x4165d5
00416647  mov     ecx, dword ptr [ebp - 0xc]
0041664a  and     ecx, 0xffff
00416650  test    ecx, ecx
00416652  je      0x41667a
00416654  mov     dl, byte ptr [ebp - 4]
00416657  push    edx
00416658  mov     eax, dword ptr [ebp - 0xc]
0041665b  and     eax, 0xffff
00416660  push    eax
00416661  push    0
00416663  mov     ecx, dword ptr [ebp - 0x1c]
00416666  and     ecx, 0xff
0041666c  imul    ecx, ecx, 0x24
0041666f  add     ecx, 0x4b2c50
00416675  call    0x4429f9
0041667a  mov     ecx, dword ptr [ebp - 0x14]
0041667d  and     ecx, 0xffff
00416683  test    ecx, ecx
00416685  je      0x4166ad
00416687  mov     dl, byte ptr [ebp - 0x18]
0041668a  push    edx
0041668b  mov     eax, dword ptr [ebp - 0x14]
0041668e  and     eax, 0xffff
00416693  push    eax
00416694  push    1
00416696  mov     ecx, dword ptr [ebp - 0x1c]
00416699  and     ecx, 0xff
0041669f  imul    ecx, ecx, 0x24
004166a2  add     ecx, 0x4b2c50
004166a8  call    0x4429f9
004166ad  mov     ecx, dword ptr [ebp - 0x10]
004166b0  and     ecx, 0xffff
004166b6  test    ecx, ecx
004166b8  je      0x4166e2
004166ba  push    0xff
004166bf  mov     edx, dword ptr [ebp - 0x10]
004166c2  and     edx, 0xffff
004166c8  push    edx
004166c9  push    2
004166cb  mov     ecx, dword ptr [ebp - 0x1c]
004166ce  and     ecx, 0xff
004166d4  imul    ecx, ecx, 0x24
004166d7  add     ecx, 0x4b2c50
004166dd  call    0x4429f9
004166e2  mov     eax, 1
004166e7  mov     esp, ebp
004166e9  pop     ebp
004166ea  ret     
00412dd6  push    ebp
00412dd7  mov     ebp, esp
00412dd9  sub     esp, 0x20
00412ddc  push    2
00412dde  mov     ecx, dword ptr [ebp + 8]
00412de1  call    0x4183f7
00412de6  mov     word ptr [ebp - 0x10], ax
00412dea  mov     eax, dword ptr [ebp - 0x10]
00412ded  and     eax, 0xffff
00412df2  cmp     eax, 0x8000
00412df7  jne     0x412e03
00412df9  mov     eax, 5
00412dfe  jmp     0x41300c
00412e03  push    0x3b
00412e05  mov     ecx, dword ptr [ebp + 8]
00412e08  call    0x4183f7
00412e0d  mov     word ptr [ebp - 8], ax
00412e11  mov     ecx, dword ptr [ebp - 8]
00412e14  and     ecx, 0xffff
00412e1a  cmp     ecx, 0x8000
00412e20  jne     0x412e2c
00412e22  mov     eax, 5
00412e27  jmp     0x41300c
00412e2c  push    0x49
00412e2e  mov     ecx, dword ptr [ebp + 8]
00412e31  call    0x4183f7
00412e36  mov     word ptr [ebp - 4], ax
00412e3a  mov     edx, dword ptr [ebp - 4]
00412e3d  and     edx, 0xffff
00412e43  cmp     edx, 0x8000
00412e49  jne     0x412e55
00412e4b  mov     eax, 5
00412e50  jmp     0x41300c
00412e55  push    0x3c
00412e57  mov     ecx, dword ptr [ebp + 8]
00412e5a  call    0x4183f7
00412e5f  mov     word ptr [ebp - 0xc], ax
00412e63  mov     eax, dword ptr [ebp - 0xc]
00412e66  and     eax, 0xffff
00412e6b  cmp     eax, 0x8000
00412e70  jne     0x412e7c
00412e72  mov     eax, 5
00412e77  jmp     0x41300c
00412e7c  push    0x49
00412e7e  mov     ecx, dword ptr [ebp + 8]
00412e81  call    0x4183f7
00412e86  mov     word ptr [ebp - 0x1c], ax
00412e8a  mov     ecx, dword ptr [ebp - 0x1c]
00412e8d  and     ecx, 0xffff
00412e93  cmp     ecx, 0x8000
00412e99  jne     0x412ea5
00412e9b  mov     eax, 5
00412ea0  jmp     0x41300c
00412ea5  push    0x3d
00412ea7  mov     ecx, dword ptr [ebp + 8]
00412eaa  call    0x4183f7
00412eaf  mov     word ptr [ebp - 0x20], ax
00412eb3  mov     edx, dword ptr [ebp - 0x20]
00412eb6  and     edx, 0xffff
00412ebc  cmp     edx, 0x8000
00412ec2  jne     0x412ece
00412ec4  mov     eax, 5
00412ec9  jmp     0x41300c
00412ece  mov     eax, dword ptr [ebp - 0x10]
00412ed1  and     eax, 0xffff
00412ed6  cmp     eax, 0xffff
00412edb  je      0x412eee
00412edd  mov     ecx, dword ptr [ebp - 0x10]
00412ee0  and     ecx, 0xffff
00412ee6  cmp     ecx, 0x400
00412eec  jl      0x412ef5
00412eee  xor     eax, eax
00412ef0  jmp     0x41300c
00412ef5  mov     edx, dword ptr [ebp - 8]
00412ef8  and     edx, 0xffff
00412efe  cmp     edx, 0xffff
00412f04  jne     0x412f0c
00412f06  mov     word ptr [ebp - 8], 0
00412f0c  mov     eax, dword ptr [ebp - 0xc]
00412f0f  and     eax, 0xffff
00412f14  cmp     eax, 0xffff
00412f19  jne     0x412f21
00412f1b  mov     word ptr [ebp - 0xc], 0
00412f21  mov     ecx, dword ptr [ebp - 0x20]
00412f24  and     ecx, 0xffff
00412f2a  cmp     ecx, 0xffff
00412f30  jne     0x412f38
00412f32  mov     word ptr [ebp - 0x20], 0
00412f38  mov     edx, dword ptr [ebp - 4]
00412f3b  and     edx, 0xffff
00412f41  cmp     edx, 0xffff
00412f47  jne     0x412f4f
00412f49  mov     word ptr [ebp - 4], 0
00412f4f  mov     eax, dword ptr [ebp - 0x1c]
00412f52  and     eax, 0xffff
00412f57  cmp     eax, 0xffff
00412f5c  jne     0x412f64
00412f5e  mov     word ptr [ebp - 0x1c], 0
00412f64  mov     byte ptr [ebp - 0x18], 0xf
00412f68  jmp     0x412f73
00412f6a  mov     cl, byte ptr [ebp - 0x18]
00412f6d  add     cl, 1
00412f70  mov     byte ptr [ebp - 0x18], cl
00412f73  mov     edx, dword ptr [ebp - 0x18]
00412f76  and     edx, 0xff
00412f7c  cmp     edx, 0x73
00412f7f  jge     0x412fa1
00412f81  mov     eax, dword ptr [ebp - 0x18]
00412f84  and     eax, 0xff
00412f89  shl     eax, 6
00412f8c  mov     ecx, dword ptr [ebp - 0x10]
00412f8f  and     ecx, 0xffff
00412f95  cmp     dword ptr [eax + 0x494fd4], ecx
00412f9b  jne     0x412f9f
00412f9d  jmp     0x412fa1
00412f9f  jmp     0x412f6a
00412fa1  mov     edx, dword ptr [ebp - 0x18]
00412fa4  and     edx, 0xff
00412faa  cmp     edx, 0x73
00412fad  jl      0x412fb3
00412faf  xor     eax, eax
00412fb1  jmp     0x41300c
00412fb3  mov     eax, dword ptr [ebp - 0x18]
00412fb6  and     eax, 0xff
00412fbb  push    eax
00412fbc  mov     ecx, 0x492f90
00412fc1  call    0x418dd0
00412fc6  mov     dword ptr [ebp - 0x14], eax
00412fc9  mov     ecx, dword ptr [ebp - 8]
00412fcc  and     ecx, 0xff
00412fd2  mov     edx, dword ptr [ebp - 0x14]
00412fd5  mov     dword ptr [edx + 0x14], ecx
00412fd8  mov     eax, dword ptr [ebp - 0xc]
00412fdb  and     eax, 0xff
00412fe0  mov     ecx, dword ptr [ebp - 0x14]
00412fe3  mov     dword ptr [ecx + 0x18], eax
00412fe6  mov     edx, dword ptr [ebp - 0x20]
00412fe9  and     edx, 0xff
00412fef  mov     eax, dword ptr [ebp - 0x14]
00412ff2  mov     dword ptr [eax + 0x1c], edx
00412ff5  mov     ecx, dword ptr [ebp - 0x14]
00412ff8  mov     dl, byte ptr [ebp - 4]
00412ffb  mov     byte ptr [ecx + 0x20], dl
00412ffe  mov     eax, dword ptr [ebp - 0x14]
00413001  mov     cl, byte ptr [ebp - 0x1c]
00413004  mov     byte ptr [eax + 0x21], cl
00413007  mov     eax, 1
0041300c  mov     esp, ebp
0041300e  pop     ebp
0041300f  ret     
004429f9  push    ebp
004429fa  mov     ebp, esp
004429fc  push    ecx
004429fd  mov     dword ptr [ebp - 4], ecx
00442a00  cmp     dword ptr [ebp + 0xc], 0xff
00442a07  je      0x442a1c
00442a09  cmp     dword ptr [ebp + 0xc], 0x68
00442a0d  jae     0x442a1c
00442a0f  mov     eax, dword ptr [ebp + 8]
00442a12  and     eax, 0xff
00442a17  cmp     eax, 2
00442a1a  jle     0x442a23
00442a1c  xor     eax, eax
00442a1e  jmp     0x442ab5
00442a23  mov     ecx, dword ptr [ebp - 4]
00442a26  call    0x418c90
00442a2b  and     eax, 0xff
00442a30  test    eax, eax
00442a32  je      0x442a3f
00442a34  mov     ecx, dword ptr [ebp - 4]
00442a37  cmp     dword ptr [ecx], 0xffff
00442a3d  jne     0x442a43
00442a3f  xor     eax, eax
00442a41  jmp     0x442ab5
00442a43  cmp     dword ptr [ebp + 0xc], 0
00442a47  jne     0x442a64
00442a49  push    0
00442a4b  mov     dl, byte ptr [ebp + 8]
00442a4e  push    edx
00442a4f  mov     eax, dword ptr [ebp - 4]
00442a52  mov     ecx, dword ptr [eax]
00442a54  imul    ecx, ecx, 0x48
00442a57  add     ecx, dword ptr [0x4d0048]
00442a5d  call    0x407fe7
00442a62  jmp     0x442aa2
00442a64  cmp     dword ptr [ebp + 0xc], 1
00442a68  jne     0x442a83
00442a6a  mov     cl, byte ptr [ebp + 8]
00442a6d  push    ecx
00442a6e  mov     edx, dword ptr [ebp - 4]
00442a71  mov     ecx, dword ptr [edx]
00442a73  imul    ecx, ecx, 0x48
00442a76  add     ecx, dword ptr [0x4d0048]
00442a7c  call    0x407dc4
00442a81  jmp     0x442aa2
00442a83  mov     al, byte ptr [ebp + 0x10]
00442a86  push    eax
00442a87  mov     ecx, dword ptr [ebp + 0xc]
00442a8a  push    ecx
00442a8b  mov     dl, byte ptr [ebp + 8]
00442a8e  push    edx
00442a8f  mov     eax, dword ptr [ebp - 4]
00442a92  mov     ecx, dword ptr [eax]
00442a94  imul    ecx, ecx, 0x48
00442a97  add     ecx, dword ptr [0x4d0048]
00442a9d  call    0x407dec
00442aa2  mov     ecx, dword ptr [ebp - 4]
00442aa5  mov     edx, dword ptr [ecx]
00442aa7  push    edx
00442aa8  call    0x479a01
00442aad  add     esp, 4
00442ab0  mov     eax, 1
00442ab5  mov     esp, ebp
00442ab7  pop     ebp
00442ab8  ret     0xc
00407d78  push    ebp
00407d79  mov     ebp, esp
00407d7b  push    ecx
00407d7c  mov     dword ptr [ebp - 4], ecx
00407d7f  mov     eax, dword ptr [ebp + 8]
00407d82  and     eax, 0xff
00407d87  imul    eax, eax, 3
00407d8a  mov     ecx, dword ptr [ebp - 4]
00407d8d  mov     dl, byte ptr [ebp + 0xc]
00407d90  mov     byte ptr [ecx + eax + 0x2e], dl
00407d94  mov     eax, dword ptr [ebp + 8]
00407d97  and     eax, 0xff
00407d9c  imul    eax, eax, 3
00407d9f  mov     ecx, dword ptr [ebp - 4]
00407da2  mov     dl, byte ptr [ebp + 0x10]
00407da5  mov     byte ptr [ecx + eax + 0x2f], dl
00407da9  mov     eax, dword ptr [ebp + 8]
00407dac  and     eax, 0xff
00407db1  imul    eax, eax, 3
00407db4  mov     ecx, dword ptr [ebp - 4]
00407db7  mov     dl, byte ptr [ebp + 0x14]
00407dba  mov     byte ptr [ecx + eax + 0x30], dl
00407dbe  mov     esp, ebp
00407dc0  pop     ebp
00407dc1  ret     0x10
00407dc4  push    ebp
00407dc5  mov     ebp, esp
00407dc7  push    ecx
00407dc8  mov     dword ptr [ebp - 4], ecx
00407dcb  push    0xff
00407dd0  push    0xff
00407dd5  push    0xff
00407dda  mov     al, byte ptr [ebp + 8]
00407ddd  push    eax
00407dde  mov     ecx, dword ptr [ebp - 4]
00407de1  call    0x407d78
00407de6  mov     esp, ebp
00407de8  pop     ebp
00407de9  ret     4
00407dec  push    ebp
00407ded  mov     ebp, esp
00407def  sub     esp, 0x18
00407df2  mov     dword ptr [ebp - 0xc], ecx
00407df5  mov     al, byte ptr [ebp + 8]
00407df8  mov     byte ptr [ebp - 0x10], al
00407dfb  cmp     byte ptr [ebp - 0x10], 0
00407dff  je      0x407e0f
00407e01  cmp     byte ptr [ebp - 0x10], 1
00407e05  je      0x407e1a
00407e07  cmp     byte ptr [ebp - 0x10], 2
00407e0b  je      0x407e25
00407e0d  jmp     0x407e30
00407e0f  mov     ecx, dword ptr [ebp + 0xc]
00407e12  sub     ecx, 2
00407e15  mov     dword ptr [ebp + 0xc], ecx
00407e18  jmp     0x407e35
00407e1a  mov     edx, dword ptr [ebp + 0xc]
00407e1d  add     edx, 0x24
00407e20  mov     dword ptr [ebp + 0xc], edx
00407e23  jmp     0x407e35
00407e25  mov     eax, dword ptr [ebp + 0xc]
00407e28  add     eax, 0x33
00407e2b  mov     dword ptr [ebp + 0xc], eax
00407e2e  jmp     0x407e35
00407e30  jmp     0x407fe1
00407e35  mov     ecx, dword ptr [ebp + 0xc]
00407e38  imul    ecx, ecx, 0x19
00407e3b  add     ecx, 0x4a1140
00407e41  call    0x40c6ea
00407e46  and     eax, 0xff
00407e4b  mov     ecx, dword ptr [ebp + 8]
00407e4e  and     ecx, 0xff
00407e54  cmp     eax, ecx
00407e56  je      0x407e5d
00407e58  jmp     0x407fe1
00407e5d  mov     dl, byte ptr [ebp + 0xc]
00407e60  push    edx
00407e61  mov     ecx, dword ptr [ebp - 0xc]
00407e64  call    0x407907
00407e69  test    eax, eax
00407e6b  jne     0x407e72
00407e6d  jmp     0x407fe1
00407e72  mov     ecx, dword ptr [ebp + 0xc]
00407e75  imul    ecx, ecx, 0x19
00407e78  add     ecx, 0x4a1140
00407e7e  call    0x40c76e
00407e83  neg     eax
00407e85  sbb     eax, eax
00407e87  and     eax, 7
00407e8a  add     eax, 3
00407e8d  mov     byte ptr [ebp - 8], al
00407e90  mov     eax, dword ptr [ebp + 0x10]
00407e93  and     eax, 0xff
00407e98  test    eax, eax
00407e9a  jne     0x407f27
00407ea0  mov     ecx, dword ptr [ebp + 0xc]
00407ea3  imul    ecx, ecx, 0x19
00407ea6  add     ecx, 0x4a1140
00407eac  call    0x40c76e
00407eb1  test    eax, eax
00407eb3  je      0x407eee
00407eb5  mov     ecx, dword ptr [ebp - 0xc]
00407eb8  movzx   eax, byte ptr [ecx + 0x2c]
00407ebc  cdq     
00407ebd  and     edx, 3
00407ec0  add     edx, eax
00407ec2  cmp     byte ptr [ecx + 0x2a], 0xff
00407ec6  jne     0x407ecf
00407ec8  call    0x40917e
00407ecd  jmp     0x407ed4
00407ecf  call    0x40917e
00407ed4  inc     eax
00407ed5  cmp     eax, 0xa
00407ed8  jbe     0x407ee3
00407eda  mov     dword ptr [ebp - 0x14], 0xa
00407ee1  jmp     0x407ee6
00407ee3  mov     dword ptr [ebp - 0x14], eax
00407ee6  mov     al, byte ptr [ebp - 0x14]
00407ee9  mov     byte ptr [ebp + 0x10], al
00407eec  jmp     0x407f25
00407eee  mov     ecx, dword ptr [ebp - 0xc]
00407ef1  xor     edx, edx
00407ef3  mov     dl, byte ptr [ecx + 0x2c]
00407ef6  cmp     edx, 0x30
00407ef9  jb      0x407f01
00407efb  mov     byte ptr [ebp + 0x10], 3
00407eff  jmp     0x407f25
00407f01  mov     eax, dword ptr [ebp - 0xc]
00407f04  xor     ecx, ecx
00407f06  mov     cl, byte ptr [eax + 0x2c]
00407f09  mov     eax, ecx
00407f0b  xor     edx, edx
00407f0d  mov     ecx, 0x12
00407f12  div     ecx
00407f14  nop     
00407f15  nop     
00407f16  call    0x427037
00407f1b  nop     
00407f1c  nop     
00407f1d  nop     
00407f1e  nop     
00407f1f  add     edx, 1
00407f22  mov     byte ptr [ebp + 0x10], dl
00407f25  jmp     0x407f53
00407f27  mov     edx, dword ptr [ebp + 0x10]
00407f2a  and     edx, 0xff
00407f30  cmp     edx, 0xff
00407f36  je      0x407f53
00407f38  mov     eax, dword ptr [ebp + 0x10]
00407f3b  and     eax, 0xff
00407f40  mov     ecx, dword ptr [ebp - 8]
00407f43  and     ecx, 0xff
00407f49  cmp     eax, ecx
00407f4b  jle     0x407f53
00407f4d  mov     dl, byte ptr [ebp - 8]
00407f50  mov     byte ptr [ebp + 0x10], dl
00407f53  mov     eax, dword ptr [ebp + 0x10]
00407f56  and     eax, 0xff
00407f5b  mov     ecx, dword ptr [ebp - 8]
00407f5e  and     ecx, 0xff
00407f64  xor     edx, edx
00407f66  cmp     eax, ecx
00407f68  setl    dl
00407f6b  dec     edx
00407f6c  and     edx, 0xff
00407f72  mov     byte ptr [ebp - 4], dl
00407f75  mov     eax, dword ptr [ebp + 8]
00407f78  and     eax, 0xff
00407f7d  cmp     eax, 2
00407f80  jne     0x407f88
00407f82  mov     byte ptr [ebp - 0x15], 0xff
00407f86  jmp     0x407f8e
00407f88  mov     cl, byte ptr [ebp + 0x10]
00407f8b  mov     byte ptr [ebp - 0x15], cl
00407f8e  mov     dl, byte ptr [ebp - 4]
00407f91  push    edx
00407f92  mov     al, byte ptr [ebp - 0x15]
00407f95  push    eax
00407f96  mov     cl, byte ptr [ebp + 0xc]
00407f99  push    ecx
00407f9a  mov     dl, byte ptr [ebp + 8]
00407f9d  push    edx
00407f9e  mov     ecx, dword ptr [ebp - 0xc]
00407fa1  call    0x407d78
00407fa6  mov     ecx, dword ptr [ebp - 0xc]
00407fa9  call    0x409500
00407fae  push    eax
00407faf  call    0x41a190
00407fb4  add     esp, 4
00407fb7  test    eax, eax
00407fb9  je      0x407fe1
00407fbb  mov     ecx, dword ptr [ebp + 0xc]
00407fbe  imul    ecx, ecx, 0x19
00407fc1  add     ecx, 0x4a1140
00407fc7  call    0x409600
00407fcc  test    eax, eax
00407fce  je      0x407fe1
00407fd0  push    1
00407fd2  mov     eax, dword ptr [ebp + 0xc]
00407fd5  add     eax, 3
00407fd8  push    eax
00407fd9  call    0x41a1b0
00407fde  add     esp, 8
00407fe1  mov     esp, ebp
00407fe3  pop     ebp
00407fe4  ret     0xc
0044cc85  push    ebp
0044cc86  mov     ebp, esp
0044cc88  sub     esp, 0x28
0044cc8b  mov     dword ptr [ebp - 0x28], ecx
0044cc8e  mov     dword ptr [ebp - 0x20], 0xffff
0044cc95  mov     dword ptr [ebp - 8], 0
0044cc9c  mov     byte ptr [ebp - 0x1c], 0
0044cca0  mov     byte ptr [ebp - 0x10], 0xf
0044cca4  mov     byte ptr [ebp - 0x14], 0x23
0044cca8  mov     ecx, 0x4ae4c8
0044ccad  call    0x40e090
0044ccb2  push    eax
0044ccb3  push    0
0044ccb5  push    0x48bb60
0044ccba  call    0x41b51e
0044ccbf  add     esp, 0xc
0044ccc2  xor     eax, eax
0044ccc4  mov     dword ptr [ebp - 0xc], eax
0044ccc7  push    eax
0044ccc8  call    0x4d67b8
0044cccd  jmp     0x44ccd4
0044cccf  add     byte ptr [eax], al
0044ccd1  inc     dword ptr [ebp - 0xc]
0044ccd4  cmp     dword ptr [ebp - 0xc], 0x73
0044ccd8  jae     0x44d08e
0044ccde  mov     ecx, dword ptr [ebp - 0xc]
0044cce1  push    ecx
0044cce2  mov     ecx, 0x492f90
0044cce7  call    0x418dd0
0044ccec  mov     dword ptr [ebp - 0x18], eax
0044ccef  mov     edx, dword ptr [ebp - 0x18]
0044ccf2  mov     dword ptr [ebp - 4], edx
0044ccf5  mov     eax, dword ptr [ebp - 4]
0044ccf8  mov     ecx, dword ptr [eax]
0044ccfa  mov     dword ptr [ebp - 0x20], ecx
0044ccfd  mov     edx, dword ptr [ebp - 4]
0044cd00  add     edx, 4
0044cd03  mov     dword ptr [ebp - 0x24], edx
0044cd06  mov     eax, dword ptr [ebp - 4]
0044cd09  mov     ecx, dword ptr [eax + 8]
0044cd0c  mov     dword ptr [ebp - 8], ecx
0044cd0f  cmp     dword ptr [ebp - 0x20], 0xffff
0044cd16  jne     0x44cd1a
0044cd18  jmp     0x44ccd1
0044cd1a  mov     edx, dword ptr [ebp - 8]
0044cd1d  and     edx, 3
0044cd20  test    edx, edx
0044cd22  jne     0x44cd5d
0044cd24  mov     eax, dword ptr [ebp - 0x24]
0044cd27  mov     cl, byte ptr [eax + 1]
0044cd2a  push    ecx
0044cd2b  mov     edx, dword ptr [ebp - 0x24]
0044cd2e  mov     al, byte ptr [edx]
0044cd30  push    eax
0044cd31  mov     ecx, dword ptr [ebp - 8]
0044cd34  push    ecx
0044cd35  mov     edx, dword ptr [ebp - 0x20]
0044cd38  push    edx
0044cd39  mov     ecx, dword ptr [ebp - 0x1c]
0044cd3c  and     ecx, 0xff
0044cd42  imul    ecx, ecx, 0x24
0044cd45  add     ecx, 0x4b2c50
0044cd4b  call    0x44274c
0044cd50  mov     al, byte ptr [ebp - 0x1c]
0044cd53  add     al, 1
0044cd55  mov     byte ptr [ebp - 0x1c], al
0044cd58  jmp     0x44d089
0044cd5d  mov     ecx, dword ptr [ebp - 8]
0044cd60  and     ecx, 1
0044cd63  test    ecx, ecx
0044cd65  jne     0x44cf24
0044cd6b  mov     edx, dword ptr [ebp - 8]
0044cd6e  and     edx, 2
0044cd71  test    edx, edx
0044cd73  je      0x44cf24
0044cd79  mov     eax, dword ptr [ebp - 0x20]
0044cd7c  push    eax
0044cd7d  call    0x41a190
0044cd82  add     esp, 4
0044cd85  test    eax, eax
0044cd87  je      0x44cdba
0044cd89  mov     ecx, dword ptr [ebp - 0x24]
0044cd8c  mov     dl, byte ptr [ecx + 1]
0044cd8f  push    edx
0044cd90  mov     eax, dword ptr [ebp - 0x24]
0044cd93  mov     cl, byte ptr [eax]
0044cd95  push    ecx
0044cd96  mov     edx, dword ptr [ebp - 8]
0044cd99  push    edx
0044cd9a  mov     eax, dword ptr [ebp - 0x20]
0044cd9d  push    eax
0044cd9e  mov     ecx, dword ptr [ebp - 0x10]
0044cda1  and     ecx, 0xff
0044cda7  imul    ecx, ecx, 0x24
0044cdaa  add     ecx, 0x4b2c50
0044cdb0  call    0x44274c
0044cdb5  jmp     0x44cee9
0044cdba  push    0
0044cdbc  mov     ecx, dword ptr [ebp - 0x20]
0044cdbf  push    ecx
0044cdc0  mov     ecx, 0x4ae4c8
0044cdc5  call    0x40e090
0044cdca  push    eax
0044cdcb  call    0x41b606
0044cdd0  add     esp, 0xc
0044cdd3  mov     edx, dword ptr [ebp - 0x24]
0044cdd6  mov     al, byte ptr [edx + 1]
0044cdd9  push    eax
0044cdda  mov     ecx, dword ptr [ebp - 0x24]
0044cddd  mov     dl, byte ptr [ecx]
0044cddf  push    edx
0044cde0  mov     eax, dword ptr [ebp - 8]
0044cde3  push    eax
0044cde4  mov     ecx, dword ptr [ebp - 0x20]
0044cde7  push    ecx
0044cde8  mov     ecx, dword ptr [ebp - 0x10]
0044cdeb  and     ecx, 0xff
0044cdf1  imul    ecx, ecx, 0x24
0044cdf4  add     ecx, 0x4b2c50
0044cdfa  call    0x44274c
0044cdff  mov     edx, dword ptr [ebp - 0x18]
0044ce02  mov     al, byte ptr [edx + 0x11]
0044ce05  push    eax
0044ce06  mov     ecx, dword ptr [ebp - 0x18]
0044ce09  mov     dl, byte ptr [ecx + 0x10]
0044ce0c  push    edx
0044ce0d  mov     ecx, dword ptr [ebp - 0x10]
0044ce10  call    0x4d3197
0044ce15  call    0x442890
0044ce1a  mov     eax, dword ptr [ebp - 0x18]
0044ce1d  mov     cl, byte ptr [eax + 0x20]
0044ce20  push    ecx
0044ce21  mov     edx, dword ptr [ebp - 0x18]
0044ce24  mov     eax, dword ptr [edx + 0x14]
0044ce27  push    eax
0044ce28  push    0
0044ce2a  mov     ecx, dword ptr [ebp - 0x10]
0044ce2d  call    0x4d3197
0044ce32  call    0x4429f9
0044ce37  xor     eax, eax
0044ce39  jmp     0x44ce3c
0044ce3b  inc     eax
0044ce3c  cmp     eax, 0x73
0044ce3f  jae     0x44ce4f
0044ce41  mov     ecx, eax
0044ce43  nop     
0044ce44  add     ecx, 0x569f00
0044ce4a  mov     byte ptr [ecx], 0
0044ce4d  jmp     0x44ce3b
0044ce4f  nop     
0044ce50  nop     
0044ce51  nop     
0044ce52  nop     
0044ce53  nop     
0044ce54  mov     ecx, dword ptr [ebp - 0x18]
0044ce57  mov     dl, byte ptr [ecx + 0x21]
0044ce5a  push    edx
0044ce5b  mov     eax, dword ptr [ebp - 0x18]
0044ce5e  mov     ecx, dword ptr [eax + 0x18]
0044ce61  push    ecx
0044ce62  push    1
0044ce64  mov     ecx, dword ptr [ebp - 0x10]
0044ce67  nop     
0044ce68  call    0x4d3197
0044ce6d  call    0x4429f9
0044ce72  push    0xff
0044ce77  mov     edx, dword ptr [ebp - 0x18]
0044ce7a  mov     eax, dword ptr [edx + 0x1c]
0044ce7d  push    eax
0044ce7e  push    2
0044ce80  mov     ecx, dword ptr [ebp - 0x10]
0044ce83  and     ecx, 0xff
0044ce89  imul    ecx, ecx, 0x24
0044ce8c  add     ecx, 0x4b2c50
0044ce92  call    0x4429f9
0044ce97  mov     ecx, dword ptr [ebp - 0x20]
0044ce9a  imul    ecx, ecx, 0x48
0044ce9d  add     ecx, dword ptr [0x4d0048]
0044cea3  call    0x40721b
0044cea8  push    eax
0044cea9  mov     ecx, dword ptr [ebp - 0x10]
0044ceac  and     ecx, 0xff
0044ceb2  imul    ecx, ecx, 0x24
0044ceb5  add     ecx, 0x4b2c50
0044cebb  call    0x43f6cd
0044cec0  mov     ecx, dword ptr [ebp - 0x20]
0044cec3  imul    ecx, ecx, 0x48
0044cec6  add     ecx, dword ptr [0x4d0048]
0044cecc  call    0x40724a
0044ced1  push    eax
0044ced2  mov     ecx, dword ptr [ebp - 0x10]
0044ced5  and     ecx, 0xff
0044cedb  imul    ecx, ecx, 0x24
0044cede  add     ecx, 0x4b2c50
0044cee4  call    0x43f70e
0044cee9  mov     ecx, dword ptr [ebp - 0x18]
0044ceec  mov     dl, byte ptr [ecx + 0xf]
0044ceef  push    edx
0044cef0  mov     eax, dword ptr [ebp - 0x18]
0044cef3  mov     cl, byte ptr [eax + 0xe]
0044cef6  push    ecx
0044cef7  mov     edx, dword ptr [ebp - 0x18]
0044cefa  xor     eax, eax
0044cefc  mov     ax, word ptr [edx + 0xe]
0044cf00  push    eax
0044cf01  mov     ecx, dword ptr [ebp - 0x18]
0044cf04  mov     dl, byte ptr [ecx + 0xc]
0044cf07  push    edx
0044cf08  mov     eax, dword ptr [ebp - 0x20]
0044cf0b  push    eax
0044cf0c  mov     ecx, 0x4b5df0
0044cf11  call    0x459d8b
0044cf16  mov     cl, byte ptr [ebp - 0x10]
0044cf19  add     cl, 1
0044cf1c  mov     byte ptr [ebp - 0x10], cl
0044cf1f  jmp     0x44d089
0044cf24  push    0
0044cf26  mov     edx, dword ptr [ebp - 0x20]
0044cf29  push    edx
0044cf2a  mov     ecx, 0x4ae4c8
0044cf2f  call    0x40e090
0044cf34  push    eax
0044cf35  call    0x41b606
0044cf3a  add     esp, 0xc
0044cf3d  mov     eax, dword ptr [ebp - 0x24]
0044cf40  mov     cl, byte ptr [eax + 1]
0044cf43  push    ecx
0044cf44  mov     edx, dword ptr [ebp - 0x24]
0044cf47  mov     al, byte ptr [edx]
0044cf49  push    eax
0044cf4a  mov     ecx, dword ptr [ebp - 8]
0044cf4d  push    ecx
0044cf4e  mov     edx, dword ptr [ebp - 0x20]
0044cf51  push    edx
0044cf52  mov     ecx, dword ptr [ebp - 0x14]
0044cf55  and     ecx, 0xff
0044cf5b  imul    ecx, ecx, 0x24
0044cf5e  add     ecx, 0x4b2c50
0044cf64  call    0x44274c
0044cf69  mov     eax, dword ptr [ebp - 0x18]
0044cf6c  mov     cl, byte ptr [eax + 0x11]
0044cf6f  push    ecx
0044cf70  mov     edx, dword ptr [ebp - 0x18]
0044cf73  mov     al, byte ptr [edx + 0x10]
0044cf76  push    eax
0044cf77  mov     ecx, dword ptr [ebp - 0x14]
0044cf7a  and     ecx, 0xff
0044cf80  imul    ecx, ecx, 0x24
0044cf83  add     ecx, 0x4b2c50
0044cf89  call    0x442890
0044cf8e  mov     ecx, dword ptr [ebp - 0x18]
0044cf91  mov     dl, byte ptr [ecx + 0x20]
0044cf94  push    edx
0044cf95  mov     eax, dword ptr [ebp - 0x18]
0044cf98  mov     ecx, dword ptr [eax + 0x14]
0044cf9b  push    ecx
0044cf9c  push    0
0044cf9e  mov     ecx, dword ptr [ebp - 0x14]
0044cfa1  and     ecx, 0xff
0044cfa7  imul    ecx, ecx, 0x24
0044cfaa  add     ecx, 0x4b2c50
0044cfb0  call    0x4429f9
0044cfb5  mov     edx, dword ptr [ebp - 0x18]
0044cfb8  mov     al, byte ptr [edx + 0x21]
0044cfbb  push    eax
0044cfbc  mov     ecx, dword ptr [ebp - 0x18]
0044cfbf  mov     edx, dword ptr [ecx + 0x18]
0044cfc2  push    edx
0044cfc3  push    1
0044cfc5  mov     ecx, dword ptr [ebp - 0x14]
0044cfc8  and     ecx, 0xff
0044cfce  imul    ecx, ecx, 0x24
0044cfd1  add     ecx, 0x4b2c50
0044cfd7  call    0x4429f9
0044cfdc  push    0xff
0044cfe1  mov     eax, dword ptr [ebp - 0x18]
0044cfe4  mov     ecx, dword ptr [eax + 0x1c]
0044cfe7  push    ecx
0044cfe8  push    2
0044cfea  mov     ecx, dword ptr [ebp - 0x14]
0044cfed  and     ecx, 0xff
0044cff3  imul    ecx, ecx, 0x24
0044cff6  add     ecx, 0x4b2c50
0044cffc  call    0x4429f9
0044d001  mov     ecx, dword ptr [ebp - 0x20]
0044d004  imul    ecx, ecx, 0x48
0044d007  add     ecx, dword ptr [0x4d0048]
0044d00d  call    0x40721b
0044d012  push    eax
0044d013  mov     ecx, dword ptr [ebp - 0x14]
0044d016  and     ecx, 0xff
0044d01c  imul    ecx, ecx, 0x24
0044d01f  add     ecx, 0x4b2c50
0044d025  call    0x43f6cd
0044d02a  mov     ecx, dword ptr [ebp - 0x20]
0044d02d  imul    ecx, ecx, 0x48
0044d030  add     ecx, dword ptr [0x4d0048]
0044d036  call    0x40724a
0044d03b  push    eax
0044d03c  mov     ecx, dword ptr [ebp - 0x14]
0044d03f  and     ecx, 0xff
0044d045  imul    ecx, ecx, 0x24
0044d048  add     ecx, 0x4b2c50
0044d04e  call    0x43f70e
0044d053  mov     edx, dword ptr [ebp - 0x18]
0044d056  mov     al, byte ptr [edx + 0xf]
0044d059  push    eax
0044d05a  mov     ecx, dword ptr [ebp - 0x18]
0044d05d  mov     dl, byte ptr [ecx + 0xe]
0044d060  push    edx
0044d061  mov     eax, dword ptr [ebp - 0x18]
0044d064  xor     ecx, ecx
0044d066  mov     cx, word ptr [eax + 0xe]
0044d06a  push    ecx
0044d06b  mov     edx, dword ptr [ebp - 0x18]
0044d06e  mov     al, byte ptr [edx + 0xc]
0044d071  push    eax
0044d072  mov     ecx, dword ptr [ebp - 0x20]
0044d075  push    ecx
0044d076  mov     ecx, 0x4b5df0
0044d07b  call    0x459d8b
0044d080  mov     dl, byte ptr [ebp - 0x14]
0044d083  add     dl, 1
0044d086  mov     byte ptr [ebp - 0x14], dl
0044d089  jmp     0x44ccd1
0044d08e  mov     esp, ebp
0044d090  pop     ebp
0044d091  ret     
0044d092  push    ebp
0044d093  mov     ebp, esp
0044d095  push    -1
0044d097  push    0x485640
0044d09c  mov     eax, dword ptr fs:[0]
0044d0a2  push    eax
0044d0a3  mov     dword ptr fs:[0], esp
0044d0aa  sub     esp, 0x124
0044d0b0  mov     dword ptr [ebp - 0x130], ecx
0044d0b6  lea     ecx, [ebp - 0x124]
0044d0bc  call    0x4032b0
0044d0c1  mov     dword ptr [ebp - 4], 0
0044d0c8  mov     eax, dword ptr [ebp - 0x130]
0044d0ce  mov     byte ptr [eax + 1], 0
0044d0d2  push    0
0044d0d4  call    0x449de6
0044d0d9  add     esp, 4
0044d0dc  push    0xe
0044d0de  call    0x42b81b
0044d0e3  add     esp, 4
0044d0e6  nop     
0044d0e7  nop     
0044d0e8  nop     
0044d0e9  nop     
0044d0ea  nop     
0044d0eb  nop     
0044d0ec  nop     
0044d0ed  nop     
0044d0ee  nop     
0044d0ef  nop     
0044d0f0  nop     
0044d0f1  nop     
0044d0f2  nop     
0044d0f3  nop     
0044d0f4  nop     
0044d0f5  nop     
0044d0f6  nop     
0044d0f7  nop     
0044d0f8  nop     
0044d0f9  nop     
0044d0fa  nop     
0044d0fb  nop     
0044d0fc  nop     
0044d0fd  nop     
0044d0fe  nop     
0044d0ff  nop     
00409600  push    ebp
00409601  mov     ebp, esp
00409603  push    ecx
00409604  mov     dword ptr [ebp - 4], ecx
00409607  mov     eax, dword ptr [ebp - 4]
0040960a  xor     ecx, ecx
0040960c  mov     cl, byte ptr [eax + 0x18]
0040960f  mov     eax, ecx
00409611  mov     esp, ebp
00409613  pop     ebp
00409614  ret     
0040dad3  push    ebp
0040dad4  mov     ebp, esp
0040dad6  push    ecx
0040dad7  mov     dword ptr [ebp - 4], ecx
0040dada  mov     al, byte ptr [ebp + 8]
0040dadd  push    eax
0040dade  mov     ecx, dword ptr [ebp - 4]
0040dae1  call    0x40db3e
0040dae6  and     eax, 0xff
0040daeb  xor     ecx, ecx
0040daed  cmp     eax, 0xff
0040daf2  jae     0x40daf5
0040daf4  inc     ecx
0040daf5  mov     esp, ebp
0040daf7  pop     ebp
0040daf8  ret     4
0041a190  push    ebp
0041a191  mov     ebp, esp
0041a193  push    dword ptr [ebp + 8]
0041a196  call    0x407bb3
0041a19b  nop     
0041a19c  nop     
0041a19d  nop     
0041a19e  nop     
0041a19f  call    0x418d80
0041a1a4  and     eax, 0xff
0041a1a9  neg     eax
0041a1ab  sbb     eax, eax
0041a1ad  inc     eax
0041a1ae  pop     ebp
0041a1af  ret     
0041a1b0  push    ebp
0041a1b1  mov     ebp, esp
0041a1b3  push    -1
0041a1b5  push    0x485189
0041a1ba  mov     eax, dword ptr fs:[0]
0041a1c0  push    eax
0041a1c1  mov     dword ptr fs:[0], esp
0041a1c8  sub     esp, 0x74
0041a1cb  lea     ecx, [ebp - 0x10]
0041a1ce  call    0x403320
0041a1d3  mov     dword ptr [ebp - 4], 0
0041a1da  push    2
0041a1dc  push    0x48bc0c
0041a1e1  lea     ecx, [ebp - 0x10]
0041a1e4  call    0x418f5c
0041a1e9  mov     dword ptr [ebp - 0x80], eax
0041a1ec  cmp     dword ptr [ebp - 0x80], 0
0041a1f0  jne     0x41a242
0041a1f2  push    0x48bc0c
0041a1f7  call    0x418ed4
0041a1fc  add     esp, 4
0041a1ff  push    eax
0041a200  lea     ecx, [ebp - 0x10]
0041a203  call    0x4190bb
0041a208  push    0x6c
0041a20a  push    0
0041a20c  lea     eax, [ebp - 0x7c]
0041a20f  push    eax
0041a210  call    0x480b30
0041a215  add     esp, 0xc
0041a218  mov     ecx, dword ptr [ebp + 8]
0041a21b  and     ecx, 0xff
0041a221  mov     dl, byte ptr [ebp + 0xc]
0041a224  mov     byte ptr [ebp + ecx - 0x7c], dl
0041a228  push    0x6c
0041a22a  lea     eax, [ebp - 0x7c]
0041a22d  push    eax
0041a22e  push    0
0041a230  lea     ecx, [ebp - 0x10]
0041a233  call    0x41929a
0041a238  lea     ecx, [ebp - 0x10]
0041a23b  call    0x4192c5
0041a240  jmp     0x41a267
0041a242  mov     cl, byte ptr [ebp + 0xc]
0041a245  mov     byte ptr [ebp - 0x7c], cl
0041a248  push    1
0041a24a  lea     edx, [ebp - 0x7c]
0041a24d  push    edx
0041a24e  mov     eax, dword ptr [ebp + 8]
0041a251  and     eax, 0xff
0041a256  push    eax
0041a257  lea     ecx, [ebp - 0x10]
0041a25a  call    0x41929a
0041a25f  lea     ecx, [ebp - 0x10]
0041a262  call    0x4192c5
0041a267  mov     dword ptr [ebp - 4], 0xffffffff
0041a26e  lea     ecx, [ebp - 0x10]
0041a271  call    0x418f49
0041a276  mov     ecx, dword ptr [ebp - 0xc]
0041a279  mov     dword ptr fs:[0], ecx
0041a280  mov     esp, ebp
0041a282  pop     ebp
0041a283  ret     
0041a284  push    ebp
0041a285  mov     ebp, esp
0041a287  push    -1
0041a289  push    0x48519c
0041a28e  mov     eax, dword ptr fs:[0]
0041a294  push    eax
0041a295  mov     dword ptr fs:[0], esp
0041a29c  sub     esp, 0x78
0041a29f  lea     ecx, [ebp - 0x10]
0041a2a2  call    0x403320
0041a2a7  mov     dword ptr [ebp - 4], 0
0041a2ae  push    2
0041a2b0  push    0x48bc0c
0041a2b5  lea     ecx, [ebp - 0x10]
0041a2b8  call    0x418f5c
0041a2bd  mov     dword ptr [ebp - 0x80], eax
00418d80  push    ebp
00418d81  mov     ebp, esp
00418d83  push    ecx
00418d84  mov     dword ptr [ebp - 4], ecx
00418d87  mov     eax, dword ptr [ebp - 4]
00418d8a  mov     al, byte ptr [eax + 0x2a]
00418d8d  mov     esp, ebp
00418d8f  pop     ebp
00409500  push    ebp
00409501  mov     ebp, esp
00409503  push    ecx
00409504  mov     dword ptr [ebp - 4], ecx
00409507  mov     eax, dword ptr [ebp - 4]
0040950a  xor     ecx, ecx
0040950c  mov     cx, word ptr [eax]
0040950f  mov     eax, ecx
00409511  and     ah, 0xf
0040c6ea  push    ebp
0040c6eb  mov     ebp, esp
0040c6ed  push    ecx
0040c6ee  mov     dword ptr [ebp - 4], ecx
0040c6f1  xor     eax, eax
0040c6f3  mov     al, byte ptr [ecx + 0x11]
0040c6f6  cmp     eax, 0xe
0040c6f9  jge     0x40c6ff
0040c6fb  xor     eax, eax
0040c6fd  jmp     0x40c726
0040c6ff  mov     edx, dword ptr [ebp - 4]
0040c702  mov     al, byte ptr [edx + 0x11]
0040c705  cmp     eax, 0x12
0040c708  jge     0x40c70e
0040c70a  mov     al, 1
0040c70c  jmp     0x40c726
0040c70e  mov     ecx, dword ptr [ebp - 4]
0040c711  xor     eax, eax
0040c713  mov     al, byte ptr [ecx + 0x11]
0040c716  cmp     eax, 0x3f
0040c719  jge     0x40c71f
0040c71b  mov     al, 2
0040c71d  jmp     0x40c726
0040c71f  cmp     eax, 0x51
0040c722  jge     0x40c71b
0040c724  mov     al, 3
0040c726  mov     esp, ebp
0040c728  pop     ebp
0040c729  ret     
0040c74c  push    ebp
0040c74d  mov     ebp, esp
0040c74f  push    ecx
0040c750  mov     dword ptr [ebp - 4], ecx
0040c753  mov     ecx, dword ptr [ebp - 4]
0040c756  call    0x40c6ea
0040c75b  and     eax, 0xff
0040c760  xor     ecx, ecx
0040c762  cmp     eax, 1
0040c765  setle   cl
0040c768  mov     eax, ecx
0040c76a  mov     esp, ebp
0040c76c  pop     ebp
0040c76d  ret     
0040c76e  push    ebp
0040c76f  mov     ebp, esp
0040c771  push    ecx
0040c772  mov     dword ptr [ebp - 4], ecx
0040c775  mov     ecx, dword ptr [ebp - 4]
0040c778  call    0x40c74c
0040c77d  test    eax, eax
0040c77f  je      0x40c7a3
0040c781  mov     eax, dword ptr [ebp - 4]
0040c784  xor     ecx, ecx
0040c786  mov     cl, byte ptr [eax + 0x11]
0040c789  mov     eax, ecx
0040c78b  cdq     
0040c78c  xor     eax, edx
0040c78e  sub     eax, edx
0040c790  and     eax, 1
0040c793  xor     eax, edx
0040c795  sub     eax, edx
0040c797  cmp     eax, 1
0040c79a  jne     0x40c7a3
0040c79c  mov     eax, 1
0040c7a1  jmp     0x40c7a5
0040c7a3  xor     eax, eax
0040c7a5  mov     esp, ebp
0040c7a7  pop     ebp
0040c7a8  ret     
0045602b  push    ebp
0045602c  mov     ebp, esp
0045602e  sub     esp, 8
00456031  mov     dword ptr [ebp - 8], ecx
00456034  mov     eax, dword ptr [ebp - 8]
00456037  mov     ecx, dword ptr [eax]
00456039  push    ecx
0045603a  call    0x456079
0045603f  add     esp, 4
00456042  mov     dword ptr [ebp - 4], eax
00456045  cmp     dword ptr [ebp - 4], -1
00456049  je      0x456070
0045604b  mov     ecx, dword ptr [ebp - 4]
0045604e  call    0x418c90
00456053  and     eax, 0xff
00456058  cmp     eax, 2
0045605b  jne     0x456070
0045605d  mov     ecx, dword ptr [ebp - 4]
00456060  call    0x472c90
00456065  test    eax, eax
00456067  jbe     0x456070
00456069  mov     edx, dword ptr [ebp - 8]
0045606c  mov     eax, dword ptr [edx]
0045606e  jmp     0x456075
00456070  mov     eax, 0xffff
00456075  mov     esp, ebp
00456077  pop     ebp
00456078  ret     
00456079  push    ebp
0045607a  mov     ebp, esp
0045607c  push    ecx
0045607d  mov     byte ptr [ebp - 4], 0
00456081  jmp     0x45608b
00456083  mov     al, byte ptr [ebp - 4]
00456086  add     al, 1
00456088  mov     byte ptr [ebp - 4], al
0045608b  mov     ecx, dword ptr [ebp - 4]
0045608e  and     ecx, 0xff
00456094  cmp     ecx, 0x73
00456097  jge     0x4560e9
00456099  mov     ecx, dword ptr [ebp - 4]
0045609c  and     ecx, 0xff
004560a2  imul    ecx, ecx, 0x24
004560a5  add     ecx, 0x4b2c50
004560ab  call    0x45f670
004560b0  cmp     eax, dword ptr [ebp + 8]
004560b3  jne     0x4560e7
004560b5  mov     ecx, dword ptr [ebp - 4]
004560b8  and     ecx, 0xff
004560be  imul    ecx, ecx, 0x24
004560c1  add     ecx, 0x4b2c50
004560c7  call    0x418c90
004560cc  and     eax, 0xff
004560d1  test    eax, eax
004560d3  je      0x4560e7
004560d5  mov     eax, dword ptr [ebp - 4]
004560d8  and     eax, 0xff
004560dd  imul    eax, eax, 0x24
004560e0  add     eax, 0x4b2c50
004560e5  jmp     0x4560ec
004560e7  jmp     0x456083
004560e9  or      eax, 0xffffffff
004560ec  mov     esp, ebp
004560ee  pop     ebp
004560ef  ret     
004560f0  push    ebp
004560f1  mov     ebp, esp
004560f3  sub     esp, 8
004560f6  mov     dword ptr [ebp - 8], ecx
004560f9  mov     eax, dword ptr [ebp - 8]
004560fc  mov     ecx, dword ptr [eax + 4]
004560ff  push    ecx
00456100  call    0x456079
00456105  add     esp, 4
00456108  mov     dword ptr [ebp - 4], eax
0045610b  cmp     dword ptr [ebp - 4], -1
0045610f  je      0x456137
00456111  mov     ecx, dword ptr [ebp - 4]
00456114  call    0x418c90
00456119  and     eax, 0xff
0045611e  cmp     eax, 2
00456121  jne     0x456137
00456123  mov     ecx, dword ptr [ebp - 4]
00456126  call    0x472c90
0045612b  test    eax, eax
0045612d  jbe     0x456137
0045612f  mov     edx, dword ptr [ebp - 8]
00456132  mov     eax, dword ptr [edx + 4]
00456135  jmp     0x45613c
00456137  mov     eax, 0xffff
0045613c  mov     esp, ebp
0045613e  pop     ebp
0045613f  ret     
004061fc  push    ebp
004061fd  mov     ebp, esp
004061ff  push    ecx
00406200  mov     dword ptr [ebp - 4], ecx
00406203  mov     eax, dword ptr [ebp - 4]
00406206  mov     cl, byte ptr [ebp + 8]
00406209  mov     byte ptr [eax], cl
0040620b  mov     edx, dword ptr [ebp - 4]
0040620e  mov     al, byte ptr [ebp + 0xc]
00406211  mov     byte ptr [edx + 1], al
00406214  mov     ecx, dword ptr [ebp + 8]
00406217  and     ecx, 0xff
0040621d  imul    ecx, ecx, 0x24
00406220  add     ecx, 0x4b2c50
00406226  mov     edx, dword ptr [ebp - 4]
00406229  mov     dword ptr [edx + 0xc], ecx
0040622c  mov     eax, dword ptr [ebp - 4]
0040622f  mov     ecx, dword ptr [eax + 0xc]
00406232  call    0x45f670
00406237  mov     ecx, dword ptr [ebp - 4]
0040623a  mov     dword ptr [ecx + 4], eax
0040623d  mov     edx, dword ptr [ebp - 4]
00406240  push    dword ptr [edx + 4]
00406243  call    0x407bb3
00406248  mov     eax, ecx
0040624a  nop     
0040624b  mov     ecx, dword ptr [ebp - 4]
0040624e  mov     dword ptr [ecx + 8], eax
00406251  mov     edx, dword ptr [ebp - 4]
00406254  xor     eax, eax
00406256  mov     al, byte ptr [edx + 1]
00406259  mov     ecx, eax
0040625b  imul    ecx, ecx, 0x24
0040625e  add     ecx, 0x4b2c50
00406264  call    0x403360
00406269  push    eax
0040626a  mov     ecx, dword ptr [ebp - 4]
0040626d  add     ecx, 0x425
00406273  call    0x4065a0
00406278  mov     ecx, dword ptr [ebp - 4]
0040627b  mov     ecx, dword ptr [ecx + 8]
0040627e  call    0x407818
00406283  mov     edx, dword ptr [ebp - 4]
00406286  mov     byte ptr [edx + 0x424], al
0040628c  push    0xff
00406291  push    0x74
00406293  mov     eax, dword ptr [ebp - 4]
00406296  add     eax, 0x10
00406299  push    eax
0040629a  call    0x47fd13
0040629f  add     esp, 0xc
004062a2  push    0
004062a4  push    0x74
004062a6  mov     ecx, dword ptr [ebp - 4]
004062a9  add     ecx, 0x84
004062af  push    ecx
004062b0  call    0x47fd13
004062b5  add     esp, 0xc
004062b8  push    0
004062ba  push    0x74
004062bc  mov     edx, dword ptr [ebp - 4]
004062bf  add     edx, 0x254
004062c5  push    edx
004062c6  call    0x47fd13
004062cb  add     esp, 0xc
004062ce  mov     eax, dword ptr [ebp - 4]
004062d1  mov     ecx, dword ptr [ebp - 4]
004062d4  mov     dl, byte ptr [ecx + 1]
004062d7  mov     byte ptr [eax + 0x10], dl
004062da  push    0xff
004062df  push    0xff
004062e4  push    0
004062e6  mov     eax, dword ptr [ebp - 4]
004062e9  add     eax, 0x11
004062ec  push    eax
004062ed  mov     ecx, dword ptr [ebp - 4]
004062f0  mov     dl, byte ptr [ecx + 0x424]
004062f6  push    edx
004062f7  mov     eax, dword ptr [ebp - 4]
004062fa  mov     cl, byte ptr [eax + 1]
004062fd  push    ecx
004062fe  mov     edx, dword ptr [ebp - 4]
00406301  mov     ecx, dword ptr [edx + 0xc]
00406304  call    0x43652e
00406309  mov     eax, dword ptr [ebp - 4]
0040630c  mov     dword ptr [eax + 0x428], 0
00406316  mov     ecx, dword ptr [ebp - 4]
00406319  mov     dword ptr [ecx + 0x42c], 0
00406323  push    0
00406325  push    0x74
00406327  mov     edx, dword ptr [ebp - 4]
0040632a  add     edx, 0x430
00406330  push    edx
00406331  call    0x47fd13
00406336  add     esp, 0xc
00406339  mov     eax, dword ptr [ebp - 4]
0040633c  mov     ecx, dword ptr [eax + 0xc]
0040633f  call    0x43ff54
00406344  mov     ecx, dword ptr [ebp - 4]
00406347  mov     dword ptr [ecx + 0x600], eax
0040634d  mov     edx, dword ptr [ebp - 4]
00406350  mov     dword ptr [edx + 0x604], 0
0040635a  mov     eax, dword ptr [ebp - 4]
0040635d  mov     dword ptr [eax + 0x60c], 0
00406367  mov     ecx, dword ptr [ebp - 4]
0040636a  mov     dword ptr [ecx + 0x610], 0
00406374  mov     edx, dword ptr [ebp - 4]
00406377  mov     ecx, dword ptr [edx + 0xc]
0040637a  call    0x406710
0040637f  test    eax, eax
00406381  je      0x406394
00406383  mov     eax, dword ptr [ebp - 4]
00406386  mov     ecx, dword ptr [eax + 4]
00406389  push    ecx
0040638a  mov     ecx, 0x4b5df0
0040638f  call    0x44f960
00406394  mov     esp, ebp
00406396  pop     ebp
00406710  push    ebp
00406711  mov     ebp, esp
00406713  push    ecx
00406714  mov     dword ptr [ebp - 4], ecx
00406717  mov     eax, dword ptr [ebp - 4]
0040671a  xor     ecx, ecx
0040671c  mov     cl, byte ptr [eax + 4]
0040671f  xor     eax, eax
00406721  cmp     ecx, 0x23
00406724  setl    al
00406727  mov     esp, ebp
00406729  pop     ebp
0040672a  ret     
0042532d  mov     eax, dword ptr [ebp - 4]
00425330  mov     ecx, dword ptr [eax + 8]
00425333  call    0x45f670
00425338  push    eax
00425339  mov     ecx, 0x4b5df0
0042533e  call    0x44f960
00425343  mov     esp, ebp
00425345  pop     ebp
00425346  ret     8
00425349  push    ebp
0044f960  push    ebp
0044f961  mov     ebp, esp
0044f963  push    ecx
0044f964  mov     dword ptr [ebp - 4], ecx
0044f967  mov     eax, dword ptr [ebp - 4]
0044f96a  mov     ecx, dword ptr [ebp + 8]
0044f96d  mov     dword ptr [eax + 4], ecx
0044f970  mov     esp, ebp
0044f972  pop     ebp
00455fdf  push    ebp
00455fe0  mov     ebp, esp
00455fe2  push    ecx
00455fe3  mov     dword ptr [ebp - 4], ecx
00455fe6  mov     eax, dword ptr [ebp - 4]
00455fe9  mov     dword ptr [eax], 0xffff
00455fef  mov     ecx, dword ptr [ebp - 4]
00455ff2  mov     dword ptr [ecx + 4], 0xffff
00455ff9  mov     esp, ebp
00455ffb  pop     ebp
00455ffc  ret     
0045f650  push    ebp
0045f651  mov     ebp, esp
0045f653  push    ecx
0045f654  mov     dword ptr [ebp - 4], ecx
0045f657  mov     eax, dword ptr [ebp - 4]
0045f65a  mov     ecx, dword ptr [ebp + 8]
0045f65d  mov     dword ptr [eax], ecx
0045f65f  mov     esp, ebp
0045f661  pop     ebp
0045f662  ret     4
0043ad79  mov     ecx, dword ptr [ebp - 0x14]
0043ad7c  push    dword ptr [ecx]
0043ad7e  mov     ecx, 0x4b5df0
0043ad83  call    0x45f650
