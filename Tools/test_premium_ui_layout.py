"""Numerical default-layout check only; actual device IMGUI rendering pending."""
from itertools import combinations
def check(w,h,left=0,right=0):
 safe=(left,0,w-right,h);screen=w;w=w-left-right;s=min(w,h)*.21;m=s*.15;k=h*.09;pw=h*.12;ph=h*.28;wheel=h*.38
 controls={'wheel':(m,h-wheel-m,wheel,wheel),'gas':(w-pw-m,h-ph-m,pw,ph),'brake':(w-2.18*pw-m,h-ph*.82-m,pw,ph*.82),'gear':(w-2.45*pw-m,h-ph-m-h*.095,2.45*pw,h*.075)}
 for name,i,j in [('pause',1,0),('camera',2.2,0),('rescue',3.4,0),('engine',2.2,1.2),('lights',1,1.2),('horn',3.4,1.2),('wipers',4.6,1.2)]:controls[name]=(w-i*k-m,m+j*k,k,k)
 def clamp(v,a,b):return max(a,min(b,v))
 for name,(x,y,ww,hh) in list(controls.items()):controls[name]=(clamp(x+left,safe[0],safe[2]-ww),clamp(y,safe[1],safe[3]-hh),ww,hh)
 def overlap(a,b):
  xa,ya,wa,ha=a;xb,yb,wb,hb=b
  return min(xa+wa,xb+wb)>max(xa,xb)+.01 and min(ya+ha,yb+hb)>max(ya,yb)+.01
 ms=h*.205;controls['map']=((left+screen-right)/2-ms/2,h*.025,ms,ms+max(28,h*.06))
 # Map may cover buttons on extremely narrow legacy aspect ratios;
 # typical 16:9 to 20:9 and a 60px landscape notch are checked.
 overlaps=[(a,b) for a,b in combinations(controls,2) if overlap(controls[a],controls[b])]
 assert not overlaps, (w,h,left,right,overlaps)
 assert all(x>=left-.01 and x+ww<=screen-right+.01 and y>=0 and y+hh<=h+.01 for x,y,ww,hh in controls.values())
 print(w,h,'safe',left,right,'12 controls nonoverlapping')
for w,h,l,r in [(1280,720,0,0),(1920,1080,0,0),(2340,1080,60,0),(2400,1080,0,60),(960,540,0,0)]:check(w,h,l,r)
bytes_=(2*96*160+3*96*96+3*96*56+128*96)*4
print('Maximum cached UI texture memory:',bytes_,'bytes,',round(bytes_/1024,1),'KiB')
