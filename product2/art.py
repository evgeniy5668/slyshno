"""Artwork for the desktop shell. Rendered once at build time."""
from pathlib import Path
import math
import numpy as np
from PIL import Image,ImageDraw
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
out=Path('build/v2/app')
out.mkdir(parents=True,exist_ok=True)
for weight,style in [(415,'Regular'),(650,'Bold')]:
    font=instantiateVariableFont(TTFont("product2/Onest.ttf"),{"wght":weight})
    family='Prism Display' if style=='Bold' else 'Prism Text'
    tag=family.replace(' ','')
    for code,value in [(3,tag+'2.0'),(1,family),(2,'Regular'),(4,family),(6,tag),(16,family),(17,'Regular')]:
        font['name'].setName(value,code,3,1,1033)
    font['OS/2'].usWeightClass=400
    font.save(out/(style+'.ttf'))

def color(t,colors):
    return np.array([np.interp(t,np.linspace(0,1,len(colors)),c) for c in zip(*colors)]).T

# A twisted stack of refracting, polished sections
def glass():
    scale=6
    w,h=374,156
    t=np.linspace(0,2*np.pi,141)
    surf=Image.new('RGBA',(w*scale,h*scale))
    colors=[(31,211,238),(21,128,255),(39,56,218),(110,47,247),(197,118,255),(64,121,255),(2,191,239),(103,63,246)]
    slices=[]
    for x in np.linspace(-24,w+24,222):
        u=x/w
        env=math.exp(-((u-.505)/.317)**2)
        y=82+24*math.sin(5.4*math.pi*u-1.9)*env+4*math.cos(9*u)
        ry=4+env*(33+20*math.cos(7*math.pi*u-3.1)+6*math.sin(25*u))
        theta=1.38*math.sin(u*math.pi*4.2-.8)
        dx=ry*(.23*np.cos(t)+.59*np.sin(t)*math.sin(theta))
        dy=ry*(np.sin(t)*(.92-.33*math.sin(theta)**2)-np.cos(t)*.43*math.sin(theta))
        coords=list(zip((x+dx)*scale,(y+dy)*scale))
        col=color(np.clip(.06+u*.88+.085*math.sin(15*u),0,1),colors)
        slices.append((coords,col,u))
    for j,(coords,col,u) in enumerate(slices):
        layer=Image.new('RGBA',surf.size)
        pen=ImageDraw.Draw(layer)
        pen.polygon(coords,fill=(*col.astype(int),19))
        for k in range(len(t)-1):
            a=t[k]
            flash=max(0,math.cos(a-3.5+u*5))**8*.92+max(0,math.cos(a-1.62-u*4))**18*.55
            c=np.clip((col*(.83+.24*math.sin(a+12*u)))*(1-flash)+255*flash,0,255)
            pen.line(coords[k:k+2],fill=(*c.astype(int),210),width=6)
        pen.line(coords[76:90],fill=(255,255,255,200),width=3)
        surf=Image.alpha_composite(surf,layer)
    surf.resize((w*3,h*3),Image.Resampling.LANCZOS).save(out/'Glass.png')
glass()

# Three off-axis capsules echo the curves of the main wave.
s=512
y,x=np.mgrid[0:s,0:s]/s
cn=color(np.clip(.1+x*.6+y*.29,0,1),[(69,223,255),(76,151,255),(64,49,237),(126,47,218),(188,121,255)])
img=Image.fromarray(np.dstack((cn,np.full_like(x,255))).astype('uint8'))
mask=Image.new('L',img.size)
ImageDraw.Draw(mask).rounded_rectangle((0,0,s-1,s-1),145,255)
img.putalpha(mask)
for i,(l,r) in enumerate([(99,157),(226,286),(353,413)]):
    d=ImageDraw.Draw(img)
    d.rounded_rectangle((l, [194,77,144][i],r,[362,435,310][i]),30,'white')

img.resize((256,256),Image.Resampling.LANCZOS).save('build/v2/icon.ico')
img.resize((128,128),Image.Resampling.LANCZOS).save(out/'Logo.png')
ImageDraw.Draw(img).ellipse((295,295,508,508),fill='#f3284e',outline='white',width=22)
img.resize((256,256),Image.Resampling.LANCZOS).save(out/'Recording.ico')

