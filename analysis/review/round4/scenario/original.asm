004143ae  push    ebp
004143af  mov     ebp, esp
004143b1  push    0
004143b3  call    0x42c858
004143b8  add     esp, 4
004143bb  mov     eax, 7
004143c0  pop     ebp
004143c1  ret     
0042c858  push    ebp
0042c859  mov     ebp, esp
0042c85b  mov     eax, dword ptr [ebp + 8]
0042c85e  push    eax
0042c85f  mov     ecx, 0x4b0770
0042c864  call    0x40d277
0042c869  mov     ecx, 0x4ac63c
0042c86e  call    0x40b8b0
0042c873  and     eax, 0xff
0042c878  cmp     eax, 2
0042c87b  jne     0x42c889
0042c87d  mov     ecx, dword ptr [ebp + 8]
0042c880  push    ecx
0042c881  call    0x42979e
0042c886  add     esp, 4
0042c889  xor     eax, eax
0042c88b  pop     ebp
0042c88c  ret     
0042c88d  push    ebp
0042c88e  mov     ebp, esp
0042c890  mov     ecx, 0x4b0770
0042c895  call    0x40d261
0042c89a  pop     ebp
0042c89b  ret     
0040d277  push    ebp
0040d278  mov     ebp, esp
0040d27a  push    ecx
0040d27b  mov     dword ptr [ebp - 4], ecx
0040d27e  mov     eax, dword ptr [ebp - 4]
0040d281  mov     cx, word ptr [ebp + 8]
0040d285  mov     word ptr [eax + 2], cx
0040d289  mov     esp, ebp
0040d28b  pop     ebp
