"""Independent numerical smoke test of the candidate forces, not Unity/PhysX runtime."""
import numpy as np
from scipy.spatial.transform import Rotation
M=2200.;dt=.02;I=np.array([4780.,4525.,1760.]);CG=np.array([0,.55,0.]);W=np.array([[.852,.44,1.512],[-.858,.44,1.507],[.853,.434,-1.305],[-.860,.434,-1.31]])
RADIUS=np.array([.434,.434,.434,.434]);K=22*.93*M;D=2*np.sqrt(K*M/4)*.72;LOAD=M*9.81/4
def unit(v):return v/max(1e-12,np.linalg.norm(v))
def curve(v,gas,grade):
 v=max(0,v);a=3.8-.8*v/5.5 if v<5.5 else 3-.6*(v-5.5)/8.4 if v<13.9 else 2.4-1.1*(v-13.9)/13.9 if v<27.8 else 1.15*np.clip(1-(v-27.8)/(172/3.6-27.8),0,1)
 return gas*(a+max(0,grade)*9.81*.95*np.clip(1-v/9,0,1)+(.0032*v*v if v<172/3.6 else 0))
def simulate(slope=0,turn=False):
 normal=unit(np.array([0,1.,-slope]));rot=Rotation.from_euler('x',-np.arctan(slope));com=np.array([0,.55+.035,0.]);vel=np.zeros(3);omega=np.zeros(3);steer=0;max_tilt=0;minw=4;records=[]
 for i in range(600):
  t=i*dt;gas=1 if 1<=t<8 else 0;brake=1 if t>=8 else 0;target=.27 if turn and 4<=t<7 else 0
  up,fw,right=rot.apply([0,1,0]),rot.apply([0,0,1]),rot.apply([1,0,0]);origin=com-rot.apply(CG);speed=vel@fw
  steer+=(target-steer)*min(1,dt*14);angle=steer*.6;drive=curve(speed,gas,fw[1]);
  if gas<.05 and brake<.05 and speed>1.5:drive-=1.4*np.clip(speed/12,.3,1)
  F=np.array([0,-M*9.81,0.]);Torque=np.zeros(3);ground=0
  for j,w in enumerate(W):
   wc=origin+rot.apply(w);h=slope*wc[2];c=h+RADIUS[j]-wc[1]+.12
   if c<=0 or up[1]<.3:continue
   ground+=1;contact=np.array([wc[0],h,wc[2]]);arm=contact-com;v=vel+np.cross(omega,arm);vn=v@normal
   load=np.clip(K*min(c,.39)-D*vn+K*6*max(0,c-.39),0,LOAD*3.3)
   ack=0
   if j<2 and abs(angle)>.001:
    radius=2.82/np.tan(abs(angle));actual=np.arctan(2.82/max(1.2,radius-np.sign(angle)*w[0]))*np.sign(angle);ack=.35*angle+.65*actual
   fwd=rot.apply(Rotation.from_euler('y',ack).apply([0,0,1]));fwd=unit(fwd-normal*(fwd@normal));side=unit(np.cross(normal,fwd));vx=v@fwd;vy=v@side
   fx=M*(drive/4-vx*.008)
   if brake>.01:fx-=np.sign(vx)*min(M*12/4*brake,abs(vx)*M*10/4)
   if gas<.05 and abs(speed)<.8 or brake>.05 and abs(speed)<.5:fx-=np.clip(vx*M*18/4,-LOAD,LOAD);fx+=fwd[1]*M*9.81/4
   fy=-vy*M*5.5/4-np.clip(vy*M*12/4,-LOAD*.5,LOAD*.5)
   vec=np.array([fx,fy]);norm=np.linalg.norm(vec);cap=load*.85*1.15
   if norm>cap and norm>0: vec*=cap/norm
   force=normal*load+vec[0]*fwd+vec[1]*side;F+=force;Torque+=np.cross(arm,force)
  F-=fw*M*.0032*speed*abs(speed)
  if ground:Torque-=right*(omega@right)*4780*.85+fw*(omega@fw)*1760*.85+up*(omega@up)*4525*.35
  vel=(vel+F/M*dt)*(1-.025*dt);com+=vel*dt
  inertia=rot.as_matrix()@np.diag(I)@rot.as_matrix().T
  omega+=(np.linalg.solve(inertia,Torque-np.cross(omega,inertia@omega)))*dt
  omega*=1-.22*dt
  if np.linalg.norm(omega)>3.5:omega=unit(omega)*3.5
  rot=Rotation.from_rotvec(omega*dt)*rot
  max_tilt=max(max_tilt,float(np.degrees(np.arccos(np.clip((rot.apply([0,1,0])@normal),-1,1)))))
  minw=min(minw,ground)
  records.append((t,speed,np.linalg.norm(vel),com.copy(),ground))
 assert np.isfinite(com).all() and max_tilt<35, (max_tilt,com)
 assert records[399][1]>5,records[399]
 assert abs(records[-1][1])<.6,records[-1]
 return dict(max_tilt_deg=round(max_tilt,2),min_wheels=minw,speed_before_braking_kmh=round(records[399][1]*3.6,1),final_speed_kmh=round(records[-1][1]*3.6,2),distance_m=round(float(np.linalg.norm(com[[0,2]])),1))
if __name__=='__main__':
 print('Flat acceleration and braking:',simulate())
 print('Turning and braking:',simulate(turn=True))
 print('15-degree climb and braking:',simulate(slope=.268))
