0040d910  push    ebp
0040d911  mov     ebp, esp
0040d913  push    ecx
0040d914  mov     dword ptr [ebp - 4], ecx
0040d917  mov     al, byte ptr [ebp + 0xa]
0040d91a  push    eax
0040d91b  mov     cl, byte ptr [ebp + 9]
0040d91e  push    ecx
0040d91f  mov     dl, byte ptr [ebp + 8]
0040d922  push    edx
0040d923  mov     ecx, dword ptr [ebp - 4]
0040d926  call    0x40d79c
0040d92b  mov     esp, ebp
0040d92d  pop     ebp
0040d92e  ret     4
0040d931  push    ebp
0040d932  mov     ebp, esp
0040d934  push    ecx
0040d935  mov     dword ptr [ebp - 4], ecx
0040d938  mov     ecx, dword ptr [ebp - 4]
0040d93b  call    0x40d6e0
0040d940  and     eax, 0xff
0040d945  xor     ecx, ecx
0040d947  cmp     eax, 0xc8
0040d94c  setne   cl
0040d94f  mov     eax, ecx
0040d951  mov     esp, ebp
0040d953  pop     ebp
0040d954  ret     
0040d955  push    ebp
0040d956  mov     ebp, esp
0040d958  push    ecx
0040d959  mov     dword ptr [ebp - 4], ecx
0040d95c  mov     al, byte ptr [ebp + 8]
0040d95f  push    eax
0040d960  mov     ecx, dword ptr [ebp - 4]
0040d963  call    0x40d9c4
0040d968  mov     byte ptr [ebp + 8], al
0040d96b  mov     ecx, dword ptr [ebp + 8]
0040d96e  and     ecx, 0xff
0040d974  cmp     ecx, 0xff
0040d97a  je      0x40d9be
0040d97c  mov     edx, dword ptr [ebp + 8]
0040d97f  and     edx, 0xff
0040d985  mov     eax, dword ptr [ebp - 4]
0040d988  xor     ecx, ecx
0040d98a  mov     cl, byte ptr [eax + edx + 0x26b]
0040d991  test    ecx, ecx
0040d993  jle     0x40d9be
0040d995  mov     edx, dword ptr [ebp + 8]
0040d998  and     edx, 0xff
0040d99e  mov     eax, dword ptr [ebp - 4]
0040d9a1  mov     cl, byte ptr [eax + edx + 0x26b]
0040d9a8  sub     cl, 1
0040d9ab  mov     edx, dword ptr [ebp + 8]
0040d9ae  and     edx, 0xff
0040d9b4  mov     eax, dword ptr [ebp - 4]
0040d9b7  mov     byte ptr [eax + edx + 0x26b], cl
0040d9be  mov     esp, ebp
0040d9c0  pop     ebp
0040d9c1  ret     4
0040d9c4  push    ebp
0040d9c5  mov     ebp, esp
0040d9c7  push    ecx
0040d9c8  mov     dword ptr [ebp - 4], ecx
0040d9cb  mov     eax, dword ptr [ebp + 8]
0040d9ce  and     eax, 0xff
0040d9d3  cmp     eax, 0x57
0040d9d6  jge     0x40d9dc
0040d9d8  or      al, 0xff
0040d9da  jmp     0x40d9e8
0040d9dc  mov     cl, byte ptr [ebp + 8]
0040d9df  sub     cl, 0x57
0040d9e2  mov     byte ptr [ebp + 8], cl
0040d9e5  mov     al, byte ptr [ebp + 8]
0040d9e8  mov     esp, ebp
0040d9ea  pop     ebp
0040d9eb  ret     4
0040d9ee  push    ebp
0040d9ef  mov     ebp, esp
0040d9f1  sub     esp, 0xc
0040d9f4  mov     dword ptr [ebp - 0xc], ecx
0040d9f7  mov     dword ptr [ebp - 4], 0
0040d9fe  mov     byte ptr [ebp - 8], 0
0040da02  jmp     0x40da0c
0040da04  mov     al, byte ptr [ebp - 8]
0040da07  add     al, 1
0040da09  mov     byte ptr [ebp - 8], al
0040da0c  mov     ecx, dword ptr [ebp - 8]
0040da0f  and     ecx, 0xff
0040da15  cmp     ecx, 0x11
0040da18  jge     0x40da3e
0040da1a  mov     edx, dword ptr [ebp - 8]
0040da1d  and     edx, 0xff
0040da23  mov     eax, dword ptr [ebp - 0xc]
0040da26  xor     ecx, ecx
0040da28  mov     cl, byte ptr [eax + edx + 0x26b]
0040da2f  test    ecx, ecx
0040da31  je      0x40da3c
0040da33  mov     dword ptr [ebp - 4], 1
0040da3a  jmp     0x40da3e
0040da3c  jmp     0x40da04
0040da3e  mov     eax, dword ptr [ebp - 4]
0040da41  mov     esp, ebp
0040da43  pop     ebp
0040da44  ret     
0040e030  push    ebp
0040e031  mov     ebp, esp
0040e033  push    ecx
0040e034  mov     dword ptr [ebp - 4], ecx
0040e037  mov     eax, dword ptr [ebp + 0xc]
0040e03a  and     eax, 0xff
0040e03f  imul    eax, eax, 3
0040e042  mov     ecx, dword ptr [ebp - 4]
0040e045  lea     edx, [ecx + eax + 0x2e]
0040e049  mov     eax, dword ptr [ebp + 8]
0040e04c  mov     cx, word ptr [edx]
0040e04f  mov     word ptr [eax], cx
0040e052  mov     dl, byte ptr [edx + 2]
0040e055  mov     byte ptr [eax + 2], dl
0040e058  mov     eax, dword ptr [ebp + 8]
0040e05b  mov     esp, ebp
0040e05d  pop     ebp
0040e05e  ret     8
0040e061  int3    
0040e062  int3    
0040e063  int3    
0040e064  int3    
0040e065  int3    
0040e066  int3    
0040e067  int3    
0040e068  int3    
0040e069  int3    
0040e06a  int3    
0040e06b  int3    
0040e06c  int3    
0040e06d  int3    
0040e06e  int3    
0040e06f  int3    
0040e070  push    ebp
0040e071  mov     ebp, esp
0040e073  push    ecx
0040e074  mov     dword ptr [ebp - 4], ecx
0040e077  mov     eax, dword ptr [ebp - 4]
0040e07a  xor     ecx, ecx
0040e07c  mov     cl, byte ptr [eax + 0x12]
0040e07f  mov     eax, ecx
0040e081  imul    eax, eax, 0x64
0040e084  mov     esp, ebp
0040e086  pop     ebp
0040e087  ret     
0040e088  int3    
0040e089  int3    
0040e08a  int3    
0040e08b  int3    
0040e08c  int3    
0040e08d  int3    
0040e08e  int3    
0040e08f  int3    
0040e090  push    ebp
0040e091  mov     ebp, esp
0040e093  push    ecx
0040e094  mov     dword ptr [ebp - 4], ecx
0040e097  push    4
0040e099  push    0
0040e09b  push    0
0040e09d  mov     ecx, dword ptr [ebp - 4]
0040e0a0  call    0x47fa40
0040e0a5  mov     esp, ebp
0040e0a7  pop     ebp
0040e0a8  ret     
0040e0a9  int3    
0040e0aa  int3    
0040e0ab  int3    
0040e0ac  int3    
0040e0ad  int3    
0040e0ae  int3    
0040e0af  int3    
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
0040dfb0  push    ebp
0040dfb1  mov     ebp, esp
0040dfb3  push    ecx
0040dfb4  mov     dword ptr [ebp - 4], ecx
0040dfb7  mov     eax, dword ptr [ebp - 4]
0040dfba  mov     cl, byte ptr [ebp + 8]
0040dfbd  mov     byte ptr [eax + 0x2a], cl
0040dfc0  mov     esp, ebp
0040dfc2  pop     ebp
0040dfc3  ret     4
0040dfc6  int3    
0040dfc7  int3    
0040dfc8  int3    
0040dfc9  int3    
0040dfca  int3    
0040dfcb  int3    
0040dfcc  int3    
0040dfcd  int3    
0040dfce  int3    
0040dfcf  int3    
0040dfd0  push    ebp
0040dfd1  mov     ebp, esp
0040dfd3  push    ecx
0040dfd4  mov     dword ptr [ebp - 4], ecx
0040dfd7  mov     eax, dword ptr [ebp - 4]
0040dfda  mov     al, byte ptr [eax + 0x26]
0040dfdd  mov     esp, ebp
0040dfdf  pop     ebp
0040dfe0  ret     
0040dfe1  int3    
0040dfe2  int3    
0040dfe3  int3    
0040dfe4  int3    
0040dfe5  int3    
0040dfe6  int3    
0040dfe7  int3    
0040dfe8  int3    
0040dfe9  int3    
0040dfea  int3    
0040dfeb  int3    
0040dfec  int3    
0040dfed  int3    
0040dfee  int3    
0040dfef  int3    
0040dff0  push    ebp
0040dff1  mov     ebp, esp
0040dff3  push    ecx
0040dff4  mov     dword ptr [ebp - 4], ecx
0040dff7  mov     eax, dword ptr [ebp - 4]
0040dffa  mov     cl, byte ptr [ebp + 8]
0040dffd  mov     byte ptr [eax + 0x2b], cl
0040e000  mov     esp, ebp
0040e002  pop     ebp
0040e003  ret     4
0040e006  int3    
0040e007  int3    
0040e008  int3    
0040e009  int3    
0040e00a  int3    
0040e00b  int3    
0040e00c  int3    
0040e00d  int3    
0040e00e  int3    
0040e00f  int3    
0040e010  push    ebp
0040e011  mov     ebp, esp
0040e013  push    ecx
0040e014  mov     dword ptr [ebp - 4], ecx
0040e017  mov     eax, dword ptr [ebp - 4]
0040e01a  mov     cl, byte ptr [ebp + 8]
0040e01d  mov     byte ptr [eax + 0x2c], cl
0040e020  mov     esp, ebp
0040e022  pop     ebp
0040e023  ret     4
0040e026  int3    
0040e027  int3    
0040e028  int3    
0040e029  int3    
0040e02a  int3    
0040e02b  int3    
0040e02c  int3    
0040e02d  int3    
0040e02e  int3    
0040e02f  int3    
004d7418  push    ebp
004d7419  mov     ebp, esp
004d741b  sub     esp, 0x10
004d741e  add     ecx, 0x2e
004d7421  mov     dword ptr [ebp - 4], ecx
004d7424  mov     dword ptr [ebp - 8], 0
004d742b  mov     dword ptr [ebp - 0xc], 0
004d7432  xor     eax, eax
004d7434  mov     ebx, dword ptr [ebp - 8]
004d7437  mov     ecx, 0x4b0783
004d743c  add     ecx, ebx
004d743e  mov     al, byte ptr [ecx]
004d7440  cmp     eax, 0xff
004d7445  jne     0x4d7478
004d7447  mov     edx, dword ptr [ebp - 4]
004d744a  mov     ebx, dword ptr [ebp - 0xc]
004d744d  add     edx, ebx
004d744f  mov     al, byte ptr [edx]
004d7451  mov     byte ptr [ecx], al
004d7453  mov     byte ptr [edx], 0xff
004d7456  mov     al, byte ptr [edx + 1]
004d7459  mov     byte ptr [ecx + 1], al
004d745c  mov     byte ptr [edx + 1], 0xff
004d7460  mov     al, byte ptr [edx + 2]
004d7463  mov     byte ptr [ecx + 2], al
004d7466  mov     byte ptr [edx + 2], 0xff
004d746a  mov     eax, dword ptr [ebp - 0xc]
004d746d  add     eax, 3
004d7470  cmp     eax, 9
004d7473  je      0x4d7483
004d7475  mov     dword ptr [ebp - 0xc], eax
004d7478  mov     eax, dword ptr [ebp - 8]
004d747b  add     eax, 3
004d747e  mov     dword ptr [ebp - 8], eax
004d7481  jmp     0x4d7434
004d7483  mov     ecx, dword ptr [ebp - 4]
004d7486  mov     byte ptr [ecx - 4], 0xff
004d748a  mov     esp, ebp
004d748c  pop     ebp
004d748d  ret     
004d748e  nop     
004d748f  nop     
004d7490  nop     
004d7491  nop     
004d7492  nop     
004d7493  nop     
004d7494  nop     
004d7495  nop     
004d7496  nop     
004d7497  nop     
004d7498  nop     
004d7499  nop     
004d749a  nop     
004d749b  nop     
004d749c  nop     
004d749d  nop     
004d749e  nop     
004d749f  nop     
004d74a0  nop     
004d74a1  nop     
004d74a2  push    0
004d74a4  push    1
004d74a6  push    0
004d74a8  push    0xff
004d74ad  push    dword ptr [ebp - 8]
004d74b0  push    dword ptr [ebp - 0x14]
004d74b3  mov     ecx, 0x4b5df0
004d74b8  call    0x457428
004d74bd  push    0
004d74bf  push    1
004d74c1  push    0
004d74c3  jmp     0x4d7599
004d74c8  nop     
004d74c9  add     byte ptr [eax], al
004d74cb  add     byte ptr [eax], al
004d74cd  add     byte ptr [eax], al
004d74cf  add     byte ptr [eax], al
004d74d1  add     byte ptr [eax], al
004d74d3  add     byte ptr [eax], al
004d74d5  add     byte ptr [eax], al
004d74d7  add     byte ptr [eax], al
004d74d9  add     byte ptr [eax], al
004d74db  add     byte ptr [eax], al
004d74dd  add     byte ptr [eax], al
004d74df  add     byte ptr [eax], al
004d74e1  add     byte ptr [eax], al
004d74e3  add     byte ptr [ebp - 0x75], dl
004d74e6  in      al, dx
004d74e7  sub     esp, 0x14
004d74ea  mov     eax, dword ptr [ebp + 0xc]
004d74ed  mov     dword ptr [ebp - 8], eax
004d74f0  mov     eax, dword ptr [ebp + 8]
004d74f3  mov     dword ptr [ebp - 4], eax
004d74f6  and     eax, 0xff
004d74fb  imul    ecx, eax, 0x24
0040d88d  mov     eax, dword ptr [ebp - 0x6c4]
0040d893  and     eax, 0xff
0040d898  cmp     eax, 0xc8
0040d89d  jl      0x40d8dc
0040d89f  mov     ecx, dword ptr [ebp + 8]
0040d8a2  and     ecx, 0xff
0040d8a8  cmp     ecx, 0xff
0040d8ae  je      0x40d8dc
0040d8b0  push    0x48b288
0040d8b5  push    0
0040d8b7  call    0x42f699
0040d8bc  add     esp, 8
0040d8bf  mov     dl, byte ptr [ebp + 0x10]
0040d8c2  push    edx
0040d8c3  mov     al, byte ptr [ebp + 0xc]
0040d8c6  push    eax
0040d8c7  mov     ecx, dword ptr [ebp + 8]
0040d8ca  and     ecx, 0xff
0040d8d0  push    ecx
0040d8d1  lea     ecx, [ebp - 0x6c0]
0040d8d7  call    0x46f034
0040d8dc  mov     dl, byte ptr [ebp - 0x6c4]
0040d8e2  mov     byte ptr [ebp - 0x6c8], dl
0040d8e8  mov     dword ptr [ebp - 4], 0xffffffff
0040d8ef  lea     ecx, [ebp - 0x6c0]
0040d8f5  call    0x40e120
0040d8fa  mov     al, byte ptr [ebp - 0x6c8]
0040d900  mov     ecx, dword ptr [ebp - 0xc]
0040d903  mov     dword ptr fs:[0], ecx
0040d90a  mov     esp, ebp
0040d90c  pop     ebp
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
0040d879  mov     ecx, dword ptr [ebp - 0x6cc]
0040d87f  mov     dl, byte ptr [ebp + 0x10]
0040d882  mov     byte ptr [ecx + eax + 0x15], dl
0040d886  jmp     0x40d88d
0040d888  jmp     0x40d7db
00418d80  push    ebp
00418d81  mov     ebp, esp
00418d83  push    ecx
00418d84  mov     dword ptr [ebp - 4], ecx
00418d87  mov     eax, dword ptr [ebp - 4]
00418d8a  mov     al, byte ptr [eax + 0x2a]
00418d8d  mov     esp, ebp
00418d8f  pop     ebp
00418d90  ret     
00418d91  int3    
00418d92  int3    
00418d93  int3    
00418d94  int3    
00418d95  int3    
00418d96  int3    
00418d97  int3    
00418d98  int3    
00418d99  int3    
00418d9a  int3    
00418d9b  int3    
00418d9c  int3    
00418d9d  int3    
00418d9e  int3    
00418d9f  int3    
00418da0  push    ebp
00418da1  mov     ebp, esp
00418da3  push    ecx
00418da4  mov     dword ptr [ebp - 4], ecx
00418da7  mov     eax, dword ptr [ebp + 8]
00418daa  and     eax, 0xff
00407bb3  push    ebp
00407bb4  mov     ebp, esp
00407bb6  mov     ecx, dword ptr [ebp + 8]
00407bb9  imul    ecx, ecx, 0x48
00407bbc  add     ecx, dword ptr [0x4d0048]
00407bc2  mov     esp, ebp
00407bc4  pop     ebp
00407bc5  ret     4
00407bc8  mov     edx, dword ptr [ebp - 0xc]
00407bcb  mov     ecx, dword ptr [edx + 8]
00407bce  push    0x54
00407bd0  call    0x407a09
00407bd5  test    eax, eax
00407bd7  je      0x4334f8
00407bdd  mov     al, 0x64
0040b922  push    ebp
0040b923  mov     ebp, esp
0040b925  mov     ecx, 0x4ac63c
0040b92a  call    0x40b8b0
0040b92f  and     eax, 0xff
0040b934  xor     ecx, ecx
0040b936  cmp     eax, 3
0040b939  sete    cl
0040b93c  mov     eax, ecx
0040b93e  pop     ebp
0040b93f  ret     
0040b940  push    ebp
0040b941  mov     ebp, esp
0040b943  sub     esp, 0x24
0040b946  mov     dword ptr [ebp - 0x24], 0x48b204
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
0046f034  push    ebp
0046f035  mov     ebp, esp
0046f037  push    ecx
0046f038  mov     dword ptr [ebp - 4], ecx
0046f03b  mov     eax, dword ptr [ebp - 4]
0046f03e  mov     cl, byte ptr [ebp + 8]
0046f041  mov     byte ptr [eax + 0xc], cl
0046f044  mov     ecx, dword ptr [ebp + 8]
0046f047  imul    ecx, ecx, 0x19
0046f04a  add     ecx, 0x4a1140
0046f050  call    0x40c6ea
0046f055  and     eax, 0xff
0046f05a  cmp     eax, 2
0046f05d  jge     0x46f073
0046f05f  mov     edx, dword ptr [ebp - 4]
0046f062  mov     al, byte ptr [ebp + 0xc]
0046f065  mov     byte ptr [edx + 0xe], al
0046f068  mov     ecx, dword ptr [ebp - 4]
0046f06b  mov     dl, byte ptr [ebp + 0x10]
0046f06e  mov     byte ptr [ecx + 0xf], dl
0046f071  jmp     0x46f081
0046f073  mov     eax, dword ptr [ebp - 4]
0046f076  mov     byte ptr [eax + 0xe], 0xff
0046f07a  mov     ecx, dword ptr [ebp - 4]
0046f07d  mov     byte ptr [ecx + 0xf], 0xff
0046f081  mov     edx, dword ptr [ebp - 4]
0046f084  mov     byte ptr [edx + 0xd], 0xc8
0046f088  mov     eax, dword ptr [ebp - 4]
0046f08b  mov     dword ptr [eax + 0x10], 1
0046f092  mov     ecx, dword ptr [0x4b6a68]
0046f098  push    ecx
0046f099  push    0x149
0046f09e  mov     ecx, dword ptr [ebp - 4]
0046f0a1  call    0x46d098
0046f0a6  mov     esp, ebp
0046f0a8  pop     ebp
0046f0a9  ret     0xc
0046f0ac  push    ebp
0046f0ad  mov     ebp, esp
0046f0af  sub     esp, 8
0046f0b2  mov     dword ptr [ebp - 4], ecx
0046f0b5  mov     eax, dword ptr [ebp + 0x10]
0046f0b8  push    eax
0046f0b9  mov     ecx, dword ptr [ebp + 0xc]
0046f0bc  push    ecx
0046f0bd  mov     edx, dword ptr [ebp + 8]
0046f0c0  push    edx
0046f0c1  mov     eax, dword ptr [ebp - 4]
0046f0c4  mov     ecx, dword ptr [eax + 4]
0046f0c7  push    ecx
0046f0c8  mov     ecx, dword ptr [ebp - 4]
0046f0cb  add     ecx, 0x14
0046f0ce  mov     edx, dword ptr [ebp - 4]
0046f0d1  mov     eax, dword ptr [edx + 0x14]
0046f0d4  call    dword ptr [eax + 0x24]
0046f0d7  test    eax, eax
0046f0d9  je      0x46f0e2
0046f0db  mov     eax, 1
