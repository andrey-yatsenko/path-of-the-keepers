"""Раны босса, трещина свода и две стадии льда. Запуск: python3 marks.py (нужны numpy и Pillow).
Лёд рисуется поверх исходных картинок UI-кита, они берутся из истории git."""
import io, math, os, random, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops
HERE=os.path.dirname(os.path.abspath(__file__)); K=os.path.join(HERE,'../../Assets/Resources/Art/Kit/')
def noise(n,rng,step):
    k=rng.random(n//step+3)*2-1; x=np.arange(n)/step; i=x.astype(int); f=x-i; f=f*f*(3-2*f); return k[i]*(1-f)+k[i+1]*f
# ---- три раны через всю линию
def gash(W=1190,H=170,s=2):
    rng=np.random.default_rng(11); W*=s;H*=s
    yy=np.arange(H)[:,None]; x=np.arange(W); out=np.zeros((H,W,4),np.float32)
    dist=np.full((H,W),-1e9,np.float32)
    for k,(cy,a,b,th) in enumerate([(0.24,0.03,0.93,0.052),(0.52,0.0,1.0,0.078),(0.79,0.08,0.985,0.055)]):
        u=(x/W-a)/(b-a); ins=(u>0)&(u<1); uu=np.clip(u,0,1)
        prof=np.minimum(1,(uu/0.16))**0.8*np.minimum(1,(1-uu)/0.38)**0.9
        mid=(cy+0.10*(0.5-uu)+0.035*np.sin(uu*5+k))*H+noise(W,rng,90*s)*3*s
        up=prof*(th*H)*(1+0.22*noise(W,rng,26*s)+0.18*noise(W,rng,9*s)); dn=prof*(th*H)*(1+0.22*noise(W,rng,31*s)+0.18*noise(W,rng,8*s))
        d=np.minimum(yy-(mid-up)[None],(mid+dn)[None]-yy).astype(np.float32); d[:,~ins]=-1e9
        dist=np.maximum(dist,d)
    body=np.clip(dist/s+0.5,0,1)
    m=Image.fromarray((body*255).astype(np.uint8))
    glow=np.asarray(m.filter(ImageFilter.GaussianBlur(9*s)),np.float32)/255
    near=np.asarray(m.filter(ImageFilter.GaussianBlur(3*s)),np.float32)/255
    depth=np.clip(dist/(7*s),0,1)[...,None]
    rim=np.array([255,92,40.]);deep=np.array([58,4,8.]);hot=np.array([255,205,130.])
    col=rim*(1-depth)+deep*depth
    e=np.clip(1-np.abs(dist/s-1.6)/1.6,0,1)[...,None]; col=col*(1-e*.75)+hot*e*.75
    g=np.clip(glow*0.75+near*0.35,0,.85)
    a=body+(1-body)*g; c=(col*body[...,None]+np.array([214,26,12.])*((1-body)*g)[...,None])/np.maximum(a,1e-4)[...,None]
    im=Image.fromarray(np.dstack([np.clip(c,0,255),a*255]).astype(np.uint8),'RGBA').resize((W//s,H//s),Image.LANCZOS)
    im.save(K+'Obj/gash_row.png'); im.transpose(Image.ROTATE_90).save(K+'Obj/gash_col.png')
def crackline(d,p,ang,L,w,rnd,dep=0):
    pts=[p]; n=max(3,int(L/14)); 
    for i in range(n):
        ang+=rnd.uniform(-.45,.45); p=(p[0]+math.cos(ang)*L/n,p[1]+math.sin(ang)*L/n); pts.append(p)
        if dep<2 and rnd.random()<.28: crackline(d,p,ang+rnd.choice([-1,1])*rnd.uniform(.5,1.1),L*rnd.uniform(.25,.45),w*.6,rnd,dep+1)
    for i in range(n): d.line([pts[i],pts[i+1]],fill=255,width=max(1,int(w*(1-.75*i/n))))
# ---- трещина в своде: одна на весь столбец
def fissure(W=170,H=1360,s=2):
    rnd=random.Random(5); m=Image.new('L',(W*s,H*s)); d=ImageDraw.Draw(m); x=W*s*.5; pts=[(x,0)]; y=0
    while y<H*s: y+=rnd.uniform(9,24)*s; vx=rnd.uniform(-1,1); x+=vx*13*s; x=min(max(x,W*s*.3),W*s*.7); pts.append((x,y))
    for i in range(len(pts)-1):
        w=int((11+4*math.sin(i*.55)+rnd.uniform(-2,2))*s*0.9); d.line([pts[i],pts[i+1]],fill=255,width=w); r=w/2; d.ellipse([pts[i+1][0]-r,pts[i+1][1]-r,pts[i+1][0]+r,pts[i+1][1]+r],fill=255)
        if rnd.random()<.3: crackline(d,pts[i],rnd.choice([0,math.pi])+rnd.uniform(-.6,.6),58*s,6*s,rnd,1)
    b=np.asarray(m,np.float32)/255; hi=np.asarray(ImageChops.offset(m,2*s,3*s).filter(ImageFilter.GaussianBlur(s)),np.float32)/255; g=np.asarray(m.filter(ImageFilter.GaussianBlur(8*s)),np.float32)/255
    dark=np.array([20,12,8.]);lip=np.array([255,214,140.]);amb=np.array([240,150,50.])
    a2=np.clip(hi*.95,0,1); a=b+(1-b)*np.maximum(a2,g*.7); c=np.where(b[...,None]>.5,dark,np.where((a2>g*.7)[...,None],lip,amb))
    Image.fromarray(np.dstack([c,a*255]).astype(np.uint8),'RGBA').resize((W,H),Image.LANCZOS).save(K+'Obj/fissure.png')
def ice():
    def orig(n): return Image.open(io.BytesIO(subprocess.check_output(['git','-C',HERE,'show','00eda03:unity/Assets/Resources/Art/Kit/Obj/'+n]))).convert('RGBA').resize((320,320),Image.LANCZOS)
    whole,cr=orig('ice2.png'),orig('ice1.png'); N=320; rng=np.random.default_rng(3); rnd=random.Random(8)
    yy,xx=np.mgrid[0:N,0:N]; A=np.asarray(whole,np.float32).copy(); al=A[...,3]/255
    # целый лёд: толстый, с инеем по краям и снежной шапкой
    e=np.minimum(np.minimum(xx,N-1-xx),np.minimum(yy,N-1-yy))/N
    nz=np.asarray(Image.fromarray((rng.random((13,13))*255).astype(np.uint8)).resize((N,N),Image.BICUBIC),np.float32)/255
    frost=np.clip((0.15+0.10*(nz-.5)-e)/0.10,0,1); cap=np.clip((0.20+0.16*(nz-.5)-yy/N)/0.03,0,1); f=np.maximum(frost*.85,cap)[...,None]
    A[...,:3]=A[...,:3]*(1-f)+np.array([246,252,255.])*f; A[...,3]=al*255*np.clip(.72+.28*f[...,0],0,1)
    Image.fromarray(np.clip(A,0,255).astype(np.uint8),'RGBA').resize((224,224),Image.LANCZOS).save(K+'Obj/ice2.png')
    # треснутый: белые разломы от удара, дыра в середине и выпавшие куски по краям
    m=Image.new('L',(N,N)); d=ImageDraw.Draw(m); c=(150,168)
    for i in range(8): crackline(d,c,i*math.pi/4+rnd.uniform(-.25,.25),205,13,rnd)
    hole=Image.new('L',(N,N)); h=ImageDraw.Draw(hole)
    def poly(cx,cy,r,n): h.polygon([(cx+math.cos(t*2*math.pi/n)*r*rnd.uniform(.55,1.15),cy+math.sin(t*2*math.pi/n)*r*rnd.uniform(.55,1.15)) for t in range(n)],fill=255)
    poly(*c,44,9); poly(312,96,40,7); poly(70,312,44,7); poly(12,40,34,6); poly(262,300,26,6)
    B=np.asarray(cr,np.float32).copy(); H=np.asarray(hole,np.float32)/255; M=np.asarray(m,np.float32)/255
    rim=np.clip(np.asarray(hole.filter(ImageFilter.MaxFilter(9)),np.float32)/255-H,0,1); sh=np.asarray(ImageChops.offset(m,4,5),np.float32)/255*(1-M)
    ba=B[...,3]/255; a=ba*.62; rgb=B[...,:3]
    for w,col,o in((sh,(20,70,120),.75),(np.maximum(M,rim),(255,255,255),1.)):
        w=(w*o)[...,None]; rgb=rgb*(1-w)+np.array(col,np.float32)*w; a=np.maximum(a,ba*w[...,0])
    a=a*(1-H)
    Image.fromarray(np.dstack([rgb,a*255]).astype(np.uint8),'RGBA').resize((224,224),Image.LANCZOS).save(K+'Obj/ice1.png')
gash();fissure();ice()
