00411046  push    ebp
00411047  mov     ebp, esp
00411049  sub     esp, 8
0041104c  push    0x17
0041104e  mov     ecx, dword ptr [ebp + 8]
00411051  call    0x4183f7
00411056  mov     word ptr [ebp - 4], ax
0041105a  cmp     ax, 0x67
0041105e  ja      0x4110d8
00411060  cmp     eax, 0x56
00411063  ja      0x4110ca
00411065  xor     edx, edx
00411067  mov     cl, byte ptr [edx + 0x4b0783]
0041106d  cmp     al, cl
0041106f  je      0x41107e
00411071  add     edx, 3
00411074  cmp     edx, 0x255
0041107a  ja      0x411087
0041107c  jmp     0x411067
0041107e  mov     byte ptr [edx + 0x4b0783], 0xff
00411085  jmp     0x4110e0
00411087  xor     edx, edx
00411089  mov     dword ptr [ebp - 8], edx
0041108c  push    edx
0041108d  call    0x407bb3
00411092  mov     edx, ecx
00411094  nop     
00411095  cmp     byte ptr [edx + 0x2a], 0
00411099  jne     0x4110bc
0041109b  cmp     byte ptr [edx + 0x2e], al
0041109e  jne     0x4110a6
004110a0  mov     byte ptr [edx + 0x2e], 0xff
004110a4  jmp     0x4110e0
004110a6  cmp     byte ptr [edx + 0x31], al
004110a9  jne     0x4110b1
004110ab  mov     byte ptr [edx + 0x31], 0xff
004110af  jmp     0x4110e0
004110b1  cmp     byte ptr [edx + 0x34], al
004110b4  jne     0x4110bc
004110b6  mov     byte ptr [edx + 0x34], 0xff
004110ba  jmp     0x4110e0
004110bc  mov     edx, dword ptr [ebp - 8]
004110bf  inc     edx
004110c0  cmp     edx, 0x400
004110c6  ja      0x4110e7
004110c8  jmp     0x411089
004110ca  sub     al, 0x57
004110cc  and     eax, 0xff
004110d1  cmp     byte ptr [eax + 0x4b09db], 0
004110d8  je      0x4110e7
004110da  dec     byte ptr [eax + 0x4b09db]
004110e0  mov     eax, 1
004110e5  jmp     0x4110e9
004110e7  xor     eax, eax
004110e9  mov     esp, ebp
004110eb  pop     ebp
004110ec  ret     
004110ed  nop     
004110ee  mov     edx, dword ptr [ebp - 8]
004110f1  push    edx
004110f2  call    0x417701
004110f7  add     esp, 4
004110fa  jmp     0x41112b
004110fc  mov     eax, dword ptr [ebp - 8]
004110ff  push    eax
00411100  call    0x4177b6
00411105  add     esp, 4
00411108  jmp     0x41112b
0041110a  mov     ecx, dword ptr [ebp - 8]
0041110d  push    ecx
0041110e  call    0x417826
00411113  add     esp, 4
00411116  jmp     0x41112b
00411118  mov     edx, dword ptr [ebp - 8]
0041111b  push    edx
0041111c  call    0x4178c6
00411121  add     esp, 4
00411124  jmp     0x41112b
00411126  mov     eax, 5
0041112b  mov     esp, ebp
0041112d  pop     ebp
0041112e  ret     
0041112f  and     ecx, dword ptr [edx]
00411131  inc     ecx
00411132  add     byte ptr [0x3700410a], ch
00411138  or      al, byte ptr [ecx + 0x55]
0041113b  mov     ebp, esp
0041113d  sub     esp, 0xc
00411140  push    2
00411142  mov     ecx, dword ptr [ebp + 8]
00411145  call    0x4183f7
0041114a  mov     word ptr [ebp - 4], ax
0041114e  push    2
00411150  mov     ecx, dword ptr [ebp + 8]
00411153  call    0x4183f7
00411158  mov     word ptr [ebp - 8], ax
0041115c  push    4
0041115e  mov     ecx, dword ptr [ebp + 8]
00411161  call    0x4183f7
00411166  mov     dword ptr [ebp - 0xc], eax
00411169  movzx   ecx, word ptr [ebp - 4]
0041116d  push    ecx
0041116e  call    0x407bb3
00411173  nop     
00411174  nop     
00411175  nop     
00411176  nop     
00411177  nop     
00411178  nop     
00411179  nop     
0041117a  nop     
0041117b  mov     edx, dword ptr [ebp - 0xc]
0041117e  cmp     edx, 0x48
00411181  jge     0x4111a2
00411183  mov     al, byte ptr [ecx + edx]
00411186  movzx   ecx, word ptr [ebp - 8]
0041118a  push    ecx
0041118b  call    0x407bb3
00411190  nop     
0040c28c  push    ebp
0040c28d  mov     ebp, esp
0040c28f  sub     esp, 0x30
0040c292  mov     dword ptr [ebp - 4], 0
0040c299  cmp     dword ptr [ebp + 8], 0x400
0040c2a0  jb      0x40c2a7
0040c2a2  jmp     0x40c533
0040c2a7  push    dword ptr [ebp + 8]
0040c2aa  call    0x407bb3
0040c2af  nop     
0040c2b0  nop     
0040c2b1  nop     
0040c2b2  mov     dword ptr [ebp - 0x1c], ecx
0040c2b5  cmp     dword ptr [ebp + 0xc], 0xffff
0040c2bc  je      0x40c2cb
0040c2be  cmp     dword ptr [ebp + 0xc], 0xff
0040c2c5  jne     0x40c3bf
0040c2cb  mov     ecx, dword ptr [ebp + 8]
0040c2ce  push    ecx
0040c2cf  call    0x41a190
0040c2d4  add     esp, 4
0040c2d7  test    eax, eax
0040c2d9  je      0x40c3a4
0040c2df  push    0
0040c2e1  lea     edx, [ebp - 0x20]
0040c2e4  push    edx
0040c2e5  mov     ecx, dword ptr [ebp - 0x1c]
0040c2e8  call    0x40e030
0040c2ed  mov     cx, word ptr [eax]
0040c2f0  mov     word ptr [ebp - 0x18], cx
0040c2f4  mov     dl, byte ptr [eax + 2]
0040c2f7  mov     byte ptr [ebp - 0x16], dl
0040c2fa  push    1
0040c2fc  lea     eax, [ebp - 0x24]
0040c2ff  push    eax
0040c300  mov     ecx, dword ptr [ebp - 0x1c]
0040c303  call    0x40e030
0040c308  mov     cx, word ptr [eax]
0040c30b  mov     word ptr [ebp - 0x10], cx
0040c30f  mov     dl, byte ptr [eax + 2]
0040c312  mov     byte ptr [ebp - 0xe], dl
0040c315  push    2
0040c317  lea     eax, [ebp - 0x28]
0040c31a  push    eax
0040c31b  mov     ecx, dword ptr [ebp - 0x1c]
0040c31e  call    0x40e030
0040c323  mov     cx, word ptr [eax]
0040c326  mov     word ptr [ebp - 8], cx
0040c32a  mov     dl, byte ptr [eax + 2]
0040c32d  mov     byte ptr [ebp - 6], dl
0040c330  mov     dword ptr [ebp - 0x14], 0
0040c337  jmp     0x40c342
0040c339  mov     eax, dword ptr [ebp - 0x14]
0040c33c  add     eax, 1
0040c33f  mov     dword ptr [ebp - 0x14], eax
0040c342  cmp     dword ptr [ebp - 0x14], 2
0040c346  ja      0x40c356
0040c348  mov     cl, byte ptr [ebp - 0x14]
0040c34b  push    ecx
0040c34c  mov     ecx, dword ptr [ebp - 0x1c]
0040c34f  call    0x407dc4
0040c354  jmp     0x40c339
0040c356  push    ecx
0040c357  mov     edx, esp
0040c359  mov     ax, word ptr [ebp - 0x18]
0040c35d  mov     word ptr [edx], ax
0040c360  mov     cl, byte ptr [ebp - 0x16]
0040c363  mov     byte ptr [edx + 2], cl
0040c366  mov     ecx, 0x4b0770
0040c36b  call    0x40d910
0040c370  push    ecx
0040c371  mov     edx, esp
0040c373  mov     ax, word ptr [ebp - 0x10]
0040c377  mov     word ptr [edx], ax
0040c37a  mov     cl, byte ptr [ebp - 0xe]
0040c37d  mov     byte ptr [edx + 2], cl
0040c380  mov     ecx, 0x4b0770
0040c385  call    0x40d910
0040c38a  push    ecx
0040c38b  mov     edx, esp
0040c38d  mov     ax, word ptr [ebp - 8]
0040c391  mov     word ptr [edx], ax
0040c394  mov     cl, byte ptr [ebp - 6]
0040c397  mov     byte ptr [edx + 2], cl
0040c39a  mov     ecx, 0x4b0770
0040c39f  call    0x40d910
0040c3a4  push    0xff
0040c3a9  push    dword ptr [ebp + 8]
0040c3ac  call    0x407bb3
0040c3b1  nop     
0040c3b2  nop     
0040c3b3  nop     
0040c3b4  nop     
0040c3b5  call    0x40dfb0
0040c3ba  jmp     0x40c533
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
004148fe  push    ebp
004148ff  mov     ebp, esp
00414901  sub     esp, 0xc
00414904  push    2
00414906  mov     ecx, dword ptr [ebp + 8]
00414909  call    0x4183f7
0041490e  mov     word ptr [ebp - 4], ax
00414912  mov     eax, dword ptr [ebp - 4]
00414915  and     eax, 0xffff
0041491a  cmp     eax, 0x8000
0041491f  jne     0x41492b
00414921  mov     eax, 5
00414926  jmp     0x4149f3
0041492b  push    0xe
0041492d  mov     ecx, dword ptr [ebp + 8]
00414930  call    0x4183f7
00414935  mov     word ptr [ebp - 0xc], ax
00414939  mov     ecx, dword ptr [ebp - 0xc]
0041493c  and     ecx, 0xffff
00414942  cmp     ecx, 0x8000
00414948  jne     0x414954
0041494a  mov     eax, 5
0041494f  jmp     0x4149f3
00414954  push    0x3e
00414956  mov     ecx, dword ptr [ebp + 8]
00414959  call    0x4183f7
0041495e  mov     word ptr [ebp - 8], ax
00414962  mov     edx, dword ptr [ebp - 8]
00414965  and     edx, 0xffff
0041496b  cmp     edx, 0x8000
00414971  jne     0x41497a
00414973  mov     eax, 5
00414978  jmp     0x4149f3
0041497a  mov     eax, dword ptr [ebp - 4]
0041497d  and     eax, 0xffff
00414982  cmp     eax, 0xffff
00414987  jne     0x414990
00414989  mov     eax, 1
0041498e  jmp     0x4149f3
00414990  mov     ecx, dword ptr [ebp - 0xc]
00414993  and     ecx, 0xffff
00414999  cmp     ecx, 0xffff
0041499f  jne     0x4149a7
004149a1  mov     word ptr [ebp - 0xc], 0xff
004149a7  mov     edx, dword ptr [ebp - 8]
004149aa  and     edx, 0xffff
004149b0  cmp     edx, 0xffff
004149b6  jne     0x4149be
004149b8  mov     word ptr [ebp - 8], 0
004149be  call    0x40b922
004149c3  test    eax, eax
004149c5  je      0x4149c9
004149c7  jmp     0x4149ee
004149c9  mov     eax, dword ptr [ebp - 8]
004149cc  and     eax, 0xffff
004149d1  push    eax
004149d2  mov     ecx, dword ptr [ebp - 0xc]
004149d5  and     ecx, 0xffff
004149db  push    ecx
004149dc  mov     edx, dword ptr [ebp - 4]
004149df  and     edx, 0xffff
004149e5  push    edx
004149e6  call    0x4d5000
004149eb  add     esp, 0xc
004149ee  mov     eax, 1
004149f3  mov     esp, ebp
004149f5  pop     ebp
004149f6  ret     
004149f7  push    ebp
004149f8  mov     ebp, esp
004149fa  sub     esp, 0x1c
004149fd  push    0x28
004149ff  mov     ecx, dword ptr [ebp + 8]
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
004d5039  nop     
004d503a  cmp     eax, 0xff
004d503f  je      0x4d5049
004d5041  jmp     0x4d504e
004d5043  mov     byte ptr [ecx + 0x2a], 0
004d5047  jmp     0x4d504e
004d5049  call    0x4d7418
004d504e  mov     esp, ebp
004d5050  pop     ebp
004d5051  ret     
004d5052  add     byte ptr [eax], al
004d5054  add     byte ptr [eax], al
004d5056  add     byte ptr [eax], al
004d5058  add     byte ptr [eax], al
004d505a  add     byte ptr [eax], al
004d505c  add     byte ptr [eax], al
004d505e  add     byte ptr [eax], al
004d5060  add     byte ptr [eax], al
004d5062  add     byte ptr [eax], al
004d5064  add     byte ptr [eax], al
004d5066  add     byte ptr [eax], al
004d5068  add     byte ptr [eax], al
004d506a  add     byte ptr [eax], al
004d506c  add     byte ptr [eax], al
004d506e  add     byte ptr [eax], al
004d5070  push    ebp
004d5071  mov     ebp, esp
004d5073  sub     esp, 0x20
004d5076  push    0x52
004d5078  mov     ecx, dword ptr [ebp + 8]
004d507b  call    0x4183f7
0040d79c  push    ebp
0040d79d  mov     ebp, esp
0040d79f  push    -1
0040d7a1  push    0x48502f
0040d7a6  mov     eax, dword ptr fs:[0]
0040d7ac  push    eax
0040d7ad  mov     dword ptr fs:[0], esp
0040d7b4  sub     esp, 0x6c0
0040d7ba  mov     dword ptr [ebp - 0x6cc], ecx
0040d7c0  lea     ecx, [ebp - 0x6c0]
0040d7c6  call    0x40e0b0
0040d7cb  mov     dword ptr [ebp - 4], 0
0040d7d2  mov     byte ptr [ebp - 0x6c4], 0
0040d7d9  jmp     0x40d7e9
0040d7db  mov     al, byte ptr [ebp - 0x6c4]
0040d7e1  add     al, 1
0040d7e3  mov     byte ptr [ebp - 0x6c4], al
0040d7e9  mov     ecx, dword ptr [ebp - 0x6c4]
0040d7ef  and     ecx, 0xff
0040d7f5  cmp     ecx, 0xc8
0040d7fb  jge     0x40d88d
0040d801  mov     edx, dword ptr [ebp - 0x6c4]
0040d807  and     edx, 0xff
0040d80d  imul    edx, edx, 3
0040d810  mov     eax, dword ptr [ebp - 0x6cc]
0040d816  xor     ecx, ecx
0040d818  mov     cl, byte ptr [eax + edx + 0x13]
0040d81c  cmp     ecx, 0xff
0040d822  jne     0x40d888
0040d824  mov     edx, dword ptr [ebp + 8]
0040d827  and     edx, 0xff
0040d82d  cmp     edx, 0xff
0040d833  je      0x40d886
0040d835  mov     eax, dword ptr [ebp - 0x6c4]
0040d83b  and     eax, 0xff
0040d840  imul    eax, eax, 3
0040d843  mov     ecx, dword ptr [ebp - 0x6cc]
0040d849  mov     dl, byte ptr [ebp + 8]
0040d84c  mov     byte ptr [ecx + eax + 0x13], dl
0040d850  mov     eax, dword ptr [ebp - 0x6c4]
0040d856  and     eax, 0xff
0040d85b  imul    eax, eax, 3
0040d85e  mov     ecx, dword ptr [ebp - 0x6cc]
0040d864  mov     dl, byte ptr [ebp + 0xc]
0040d867  mov     byte ptr [ecx + eax + 0x14], dl
0040d86b  mov     eax, dword ptr [ebp - 0x6c4]
0040d871  and     eax, 0xff
0040d876  imul    eax, eax, 3
0040d879  mov     ecx, dword ptr [ebp - 0x6cc]
