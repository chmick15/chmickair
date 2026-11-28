# Musique électro synthétisée (128 BPM, la mineur) pour la promo : grosse caisse, basse, arpège, charleston. Usage : durée sortie.wav
import sys, math, random, struct, wave
D=float(sys.argv[1]); R=44100; b=60/128; N=int(D*R); random.seed(1)
roots=[55,43.65,65.41,49]; arp=[1,1.189,1.498,2]
out=[]
for i in range(N):
    t=i/R; p=t%b; s=t%(b/2); bar=int(t/(4*b))%4; f0=roots[bar]
    k=0.9*math.sin(2*math.pi*(45*p+90*(1-math.exp(-p*30))/30))*math.exp(-p*9)
    bs=0.32*math.sin(2*math.pi*f0*t)*math.exp(-s*5)*(1-math.exp(-s*60))
    q=t%(b/4); n=int(t/(b/4))%8; fa=f0*8*arp[n%4]
    ar=0.16*(2*((fa*t)%1)-1)*math.exp(-q*14)*(0.6 if t<b*8 else 1)
    h=0.07*(random.random()*2-1)*math.exp(-((t+b/2)%b)*60)
    v=(k+bs+ar+h)*0.75
    fade=min(1,t/0.3,(D-t)/1.2); v=max(-1,min(1,v*max(fade,0)))
    out.append(struct.pack('<h',int(v*32000)))
w=wave.open(sys.argv[2],'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes(b''.join(out)); w.close()
