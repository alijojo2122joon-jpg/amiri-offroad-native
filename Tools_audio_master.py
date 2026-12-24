"""Edit only already-authorized non-musical original game recordings.
Trim original loop points, seam crossfade, modest highpass/lowpass and peak-safe RMS matching."""
import numpy as np,subprocess,re,json, pathlib
from scipy.signal import butter,sosfiltfilt
base=pathlib.Path('amiri-native/original');dest=pathlib.Path('amiri-native/stage29-quiet-cabin/Assets/Resources/Audio')
loop=json.loads(re.search(r'window\.__loopO=(\{.*?\})', (base/'index.html').read_text()).group(1))
roles={**{n:-18 for n in ['e_ci','e_c1','e_c2','e_c3','e_c4']},**{n:-23 for n in ['r_gravel','r_gravin','r_roadin','road','r_snow']},'r_snow':-26,'rain':-28,'rainroof':-26,'r_windin':-27}
for n,target in roles.items():
 p=base/'snd'/f'{n}.ogg';raw=subprocess.check_output(['ffmpeg','-v','error','-i',str(p),'-f','f32le','-ac','1','-ar','44100','-'])
 x=np.frombuffer(raw,dtype='<f4').astype(np.float64)
 if n in loop:x=x[:round(loop[n]*44100)]
 x=sosfiltfilt(butter(2,[32,9200],btype='bandpass',fs=44100,output='sos'),x)
 N=min(441,len(x)//8);w=np.linspace(0,1,N)
 cross=x[-N:]*(1-w)+x[:N]*w;x=np.concatenate([x[N:-N],cross])
 if n=='r_snow':x=.09*np.tanh(x/.09)
 rms=np.sqrt(np.mean(x*x));gain=min(10**(target/20)/max(rms,1e-8),.78/max(np.max(abs(x)),1e-8));x*=gain
 # Vorbis encode only existing edited samples.
 out=dest/f'mix_{n}.ogg'
 subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar','44100','-ac','1','-i','-','-c:a','libvorbis','-q:a','3',str(out)],input=x.astype('<f4').tobytes(),check=True)
 print(n,'duration',round(len(x)/44100,2),'RMS dB',round(20*np.log10(np.sqrt(np.mean(x*x))),1),'peak',round(np.max(abs(x)),2),'seam delta',round(abs(x[-1]-x[0]),4),out.stat().st_size)
