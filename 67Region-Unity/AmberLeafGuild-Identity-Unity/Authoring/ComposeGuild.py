"""Original three-part guild score and desk Foley. Run with Python 3 and numpy."""
from pathlib import Path
import sys, wave
import numpy as np

output = Path(sys.argv[1])
output.mkdir(exist_ok=True, parents=True)
rate = 22050
beat = .72
length = round(32 * beat * rate)
rng = np.random.default_rng(2403)

def save(name, data):
    peak = max(.001, float(np.max(np.abs(data))))
    data = np.round(data * (.78/peak) * 32767).astype('<i2')
    with wave.open(str(output/(name+'.wav')), 'wb') as out:
        out.setnchannels(data.shape[1] if data.ndim == 2 else 1)
        out.setsampwidth(2); out.setframerate(rate); out.writeframes(data.tobytes())

def note(midi, duration, voice):
    f = 440 * 2 ** ((midi-69)/12)
    t = np.arange(int(duration*rate))/rate
    if voice == 'bow':
        vibrato = .28*np.sin(t*2*np.pi*4.5)
        phase = 2*np.pi*f*t + vibrato
        signal = np.sin(phase) + .28*np.sin(phase*2) + .09*np.sin(phase*3)
        env = (1-np.exp(-t*3.6)) * np.minimum(1, (duration-t)/.65)**1.8
    else:
        signal = np.zeros(len(t))
        for h,a in [(1,1),(2,.42),(3,.21),(4,.13),(6,.06)]:
            signal += a*np.sin(2*np.pi*f*h*t + .03*h)*np.exp(-t*(1.9+h*.74))
        env=(1-np.exp(-t*158))*np.minimum(1,(duration-t)/.11)
    return signal*env

def add(track, step, pitch, duration, strength, pan, voice='lute'):
    samples = note(pitch, duration, voice)
    stereo = samples[:,None]*np.array([np.sqrt(1-pan),np.sqrt(pan)])[None,:]*strength
    index=(round(step*beat*rate)+np.arange(len(samples)))%length
    track[index] += stereo

progressions = {
    'Morning': [[50,57,62,65,69],[48,55,60,64,67],[53,60,65,69,72],[48,55,62,64,67]],
    'Day': [[55,62,67,71,74],[52,59,64,67,71],[48,55,62,64,67],[50,57,62,65,69]],
    'Evening': [[50,57,62,65,69],[46,53,58,62,65],[53,60,64,69,72],[48,55,60,64,67]]
}
for period, chords in progressions.items():
    track=np.zeros((length,2))
    for bar in range(8):
        chord=chords[(bar//2)%4]
        add(track,bar*4,chord[0],2.7,.55,.38)
        if period=='Evening':
            add(track,bar*4+.02,chord[1],3.3,.22,.65,'bow')
            for t,j in [(1.5,2),(2.75,3)]: add(track,bar*4+t,chord[j],1.8,.31,.46)
        else:
            for t,j in [(0.52,1),(1.03,2),(1.79,4),(2.52,3),(3.30,2)]:
                if period=='Morning' and j==4 and bar%2==0: continue
                add(track,bar*4+t,chord[j],1.9,.30 if j<3 else .36,.45+j*.048)
        if bar in (1,3,6) and period!='Evening':
            add(track,bar*4+2.04,chord[4]+(0 if bar!=3 else 2),1.75,.14,.64,'bow')
    dry=track.copy()
    for delay,gain in [(.073,.16),(.139,.08),(.219,.045)]:
        track += np.roll(dry[:,::-1],round(delay*rate),axis=0)*gain
    save(period,track)

for name, dur in [('Step',.26),('Seal',.31),('Cord',.40)]:
    t=np.arange(round(dur*rate))/rate
    noise=rng.normal(0,1,len(t))
    low=np.convolve(noise,np.ones(15)/15,mode='same')
    if name=='Step':
        s=.82*np.sin(2*np.pi*(76*t+2*(1-np.exp(-30*t))))*np.exp(-24*t)+.65*low*np.exp(-15*t)
    elif name=='Seal':
        s=np.sin(2*np.pi*120*t)*np.exp(-25*t)+.57*np.sin(2*np.pi*247*t)*np.exp(-38*t)+.60*noise*np.exp(-110*t)
    else:
        s=(noise*.14+low*.7)*(.45+.55*np.sin(t*49)**2)*np.sin(np.pi*t/dur)**1.5
    save(name,s*(1-np.exp(-t*330))*np.minimum(1,(dur-t)/.018))

