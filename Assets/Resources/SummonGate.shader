Shader "YGO/SummonGate"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _Phase ("Phase", Range(0,1)) = 0
        _Method ("Method", Float) = 0
        _Units ("Units", Float) = 0
        _Markers ("Link Markers", Float) = 0
        _View ("Viewport", Vector) = (1.77778,0.535,0.545,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Phase, _Method, _Units, _Markers;
            float4 _View;
            static const float TAU = 6.28318531;
            static const float3 ice = float3(.09,.57,1);
            static const float3 amber = float3(1,.53,.10);
            static const float3 jade = float3(.06,1,.61);
            static const float3 rose = float3(1,.075,.24);
            static const float3 violet = float3(.49,.18,1);

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half alpha : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.alpha = v.color.a;
                return o;
            }

            float2 spin(float2 p, float a)
            {
                float c = cos(a), s = sin(a);
                return float2(c*p.x-s*p.y,s*p.x+c*p.y);
            }

            float hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.11369,.13787));
                h += dot(h, h.yzx + 19.19);
                return frac((h.x+h.y)*h.z);
            }

            float field(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }

            float halo(float d, float scale)
            {
                d *= scale;
                return rcp(1+d*d);
            }
            float wire(float d)
            {
                return halo(d,565) + .34*halo(d,95);
            }
            float spoke(float x)
            {
                return abs(frac(x+.5)-.5);
            }
            float sparkle(float2 p,float size)
            {
                p/=size;
                float r2=dot(p,p);
                return 1.2/(1+r2*8)+(.54/(1+39*p.x*p.x)+.79/(1+55*p.y*p.y))/(1+r2*.36);
            }
            // Polar space folded into one sector; distances are in half-screen heights.
            float2 fold(float radius,float angle,float n)
            {
                return spin(float2(radius,0), (frac(angle*n/TAU+.5)-.5)*TAU/n);
            }

            float3 fusion(float2 p,float t,float r,float a)
            {
                float3 sum=0;
                float shrink=1-.57*smoothstep(.62,1,t);
                float x=r/shrink;
                float twist=a+4.85*log(x+.23)-7.2*t;
                float2 v=spin(float2(1,0),twist);
                float f=field(v*3.8+x*5.7-t*5);
                float g=field(v*11+x*13+t*9);
                float h=field(v*32+x*31+t*19);
                float d=v.y+.22*(f-.5)+.13*(g-.5)+.043*(h-.5);
                float3 ink=lerp(float3(.10,.35,1),float3(1,.28,.033),smoothstep(-.15,.15,v.x));
                float cloud=halo(d,2.5)*(.20+f*.56+g*.54+h*.18);
                sum+=ink*(cloud + halo(d-.24,7.5)*.58);
                sum+=lerp(ink,1,.27)*(.75*halo(d,47)+.23*halo(d+.20,92)+.17*halo(d-.31,130));
                sum+=ink*.36*pow(abs(sin(d*23+g*3+x*7)),12)*halo(d,3.6);
                sum+=violet*halo(v.x+.16*(g-.5),5)*.52;
                sum*=1-smoothstep(.55,1.5,x);
                float2 heads=spin(p, -7.2*t+1.4);
                sum+=lerp(ice,amber,step(0,heads.x))*sparkle(float2(abs(heads.x)-.64*shrink,heads.y),.061);
                return sum + float3(.81,.59,1)*halo(r,8)*(.54+t);
            }

            float3 synchro(float2 p,float t,float r)
            {
                float3 sum=0;
                float pulse=smoothstep(.51,.99,t);
                float column=halo(p.x,17-8*pulse);
                float rays=field(float2(p.x*48,p.y*.85-t*2.8));
                sum+=jade*column*(.33+pulse+.42*rays);
                sum+=float3(.66,1,.97)*halo(p.x,130-89*pulse)*(.45+1.1*pulse);
                sum+=jade*halo(p.x,3)*pow(rays,3)*.61;
                float count=clamp(_Units,1,6);
                [loop] for(int i=0;i<6;i++)
                {
                    if (i>=count) break;
                    float z=(i+.5)/count;
                    float enter=smoothstep(z*.33,z*.33+.20,t);
                    float y=(z-.5)*1.12*(1-.72*pulse);
                    float2 q=spin(p,float(.10-.23*t));
                    q.y=(q.y-y)*3.31;
                    float size=(.77-.33*z)*(.42+.58*enter)*(1-.29*pulse);
                    float d=length(q)-size;
                    float theta=atan2(q.y,q.x+.00001);
                    float s=theta/TAU+t*(.38+z*.47);
                    float band=1-smoothstep(.007,.014,abs(d-.067));
                    float ticks=1-smoothstep(.08,.24,spoke(72*s));
                    float rim=wire(d)*1.14+wire(d+.034)*.52+wire(d-.095)*.45;
                    float glint=halo(spoke(s*4),18);
                    float3 c=lerp(jade,float3(.5,1,1),z);
                    sum+=enter*(c*(rim+.29*halo(d,17)+band*ticks*.86+glint*halo(d,20))+
                        float3(.82,1,.91)*halo(d,203)*.72);
                }
                [unroll] for(int j=0;j<5;j++)
                {
                    float h=frac(j*.2+t*.69);
                    float2 pos=float2(.10*sin(h*TAU+t*5),h*1.65-.80);
                    sum+=float3(.85,1,.55)*sparkle(p-pos,.035)*sin(h*3.14159);
                }
                return sum;
            }

            float3 overlay(float2 p,float t,float r,float a)
            {
                float2 q=spin(p,-.32);
                q.y*=2.98;
                float d=length(q);
                float phi=atan2(q.y,q.x+.00001);
                float horizon=.345*(1-.55*smoothstep(.68,1,t));
                float f=field(float2(d*37-t*5,cos(phi-d*3+t*7)*4));
                float g=field(float2(d*9+f, sin(phi+d*4+t*6)*5));
                float3 disk=lerp(violet,amber,smoothstep(.23,.85,f*g+.20));
                float3 sum=disk*(halo(d-.54,9)+.47*halo(d-.68,11))*(.48+f+g);
                sum+=amber*(wire(d-.89)*.94+wire(d-.94)*.40+wire(d-.42)*.62);
                sum+=violet*halo(r-horizon,5)*(.80+.36*sin(11*a+23*r-6*t));
                sum*=smoothstep(horizon-.04,horizon+.037,r);
                sum+=lerp(amber,float3(1,.96,.75),.4)*(.67*wire(r-horizon)+.25*halo(r-horizon,37));
                sum+=violet*halo(r-horizon-.085,29)*.4;
                float count=clamp(_Units,0,8);
                [loop] for(int j=0;j<8;j++)
                {
                    if (j>=count) break;
                    float u=j/max(1,count)*TAU+t*6;
                    float2 pos=spin(float2(cos(u),sin(u)/2.98)*.89,.32);
                    sum+=float3(1,.81,.24)*sparkle(p-pos,.053);
                }
                return sum;
            }

            float3 circuit(float2 p,float t,float r,float a)
            {
                float sector=floor(a*8/TAU+.5);
                float idx=sector<0?sector+8:sector;
                float2 q=fold(r,a,8);
                float2 dir=round(spin(float2(1,0),sector*TAU/8));
                float bit=dir.x+3*dir.y+4;
                float enabled=step(1,fmod(floor(_Markers*exp2(-bit)),2));
                float on=enabled*smoothstep(.14+idx*.056,.26+idx*.056,t);
                float3 cyan=float3(.02,.78,1);
                float3 col=lerp(cyan,float3(1,.12,.07),on);
                float x=q.x, y=abs(q.y);
                float d=max(abs(x+y-.711)-.043, y-.118);
                float3 sum=cyan*(.8*wire(x-.57)+.51*wire(x-.535)+.73*wire(x-.843));
                sum+=col*(.45+on)*(.7*wire(d)+(.19+.48*on)*(1-smoothstep(-.003,.003,d))+halo(d,35)*.41);
                float inner=fold(r,a+t*1.69,4).x;
                sum+=ice*wire(inner-.327)*.5+cyan*wire(inner-.36)*.25;
                float circuitY=y-min(.23,max(0,x-.91))*.63;
                float lanes=wire(circuitY-.060)+wire(circuitY-.103)*.59+wire(circuitY-.167)*.43;
                float run=frac(x*1.17-t*2+idx*.343);
                sum+=col*lanes*smoothstep(.81,.91,x)*(.34+.76*halo(run-.5,15))*(1-smoothstep(.95,1.77,x));
                sum+=col*sparkle(float2(x-.775,y),.041)*(.21+1.03*on);
                sum+=cyan*(.14*halo(x-.48,7)+.10*halo(x-.84,8));
                sum+=cyan*wire(q.y)*smoothstep(.20,.49,x)*(1-smoothstep(.50,.57,x))*.66;
                return sum;
            }

            float3 seal(float2 p,float t,float r,float a)
            {
                float3 blue=float3(.085,.29,1);
                float3 gold=float3(1,.78,.30);
                float x=a/TAU+t*.13;
                float2 ray=fold(r,a+t*1.74,12);
                float blade=abs(ray.x-.525)+abs(ray.y)*2.05-.137;
                float diamond=abs(ray.x-.79)+abs(ray.y)-.050;
                float3 sum=blue*(.44*halo(r-.52,5)+.40*halo(r-.77,13));
                sum+=gold*(.76*wire(blade)+.95*wire(diamond)+.54*wire(r-.664)+.43*wire(r-.719));
                sum+=ice*(wire(r-.70)+.52*wire(r-.382)+.52*wire(r-.852));
                sum+=gold*(1-smoothstep(.012,.018,abs(r-.685)))*(1-smoothstep(.07,.20,spoke(120*x)))*.85;
                float tri=abs(fold(r,a-t*1.2,3).x-.295);
                float tri2=abs(fold(r,a-t*1.2+3.14159,3).x-.295);
                sum+=ice*wire(min(tri,tri2))*.94;
                sum+=gold*sparkle(ray-float2(.79,0),.019)*.95;
                float2 gem=spin(p,-.16*sin(t*TAU));
                float edge=abs(gem.x)*1.62+abs(gem.y)-.265;
                sum+=gold*wire(edge)*1.21+ice*halo(edge,17)*.64;
                sum+=blue*halo(p.x,15)*(.3+.48*sin(t*4+p.y));
                return sum;
            }

            float3 pendulum(float2 p,float t,float r)
            {
                float2 q=p-float2(0,.91);
                float rr=length(q);
                float a=atan2(q.x,-q.y+.00001);
                float3 col=lerp(rose,ice,smoothstep(-.05,.05,p.x));
                float arc=1-smoothstep(.87,1.18,abs(a));
                float3 sum=col*arc*(.71*wire(rr-1.36)+.53*wire(rr-1.49)+.26*halo(rr-1.44,14));
                sum+=col*arc*(1-smoothstep(.021,.030,abs(rr-1.44)))*(1-smoothstep(.09,.15,spoke(a*21)));
                float swing=.84*sin(t*7.85398-1.5707963)*(1-smoothstep(.79,1,t));
                float2 axis=spin(q,-swing);
                sum+=float3(.76,.83,1)*wire(axis.x)*smoothstep(-.95,-.91,axis.y)*.81;
                float2 v=axis+float2(0,1.125);
                float cut=abs(v.x)*1.85+abs(v.y)-.35;
                float3 crystal=lerp(rose,ice,step(0,v.x));
                sum+=crystal*(wire(cut)+.6*halo(cut,17)+.6*(1-smoothstep(-.1,.01,cut)));
                sum+=float3(1,.91,.61)*wire(cut+.085)*.82+sparkle(v,.058)*.85;
                sum+=col*.33*halo(abs(p.x)-.935,8);
                float2 side=float2(abs(p.x)-.956,p.y-.17);
                float facet=abs(side.x)*1.87+abs(side.y);
                sum+=col*(wire(facet-.28)+.42*wire(facet-.38)+.67*halo(facet,4.5));
                sum+=col*sparkle(side,.052);
                return sum;
            }

            float sky(float2 p,float t,float density)
            {
                float2 q=p*density;
                float2 cell=floor(q);
                float f=hash(cell);
                float2 offset=float2(frac(f*67),frac(f*349));
                float2 dist=frac(q)-.12-.76*offset;
                float flicker=.64+.36*sin(t*8+f*692);
                return smoothstep(.70,1,f)*flicker*halo(length(dist),40);
            }

            half4 frag(v2f i) : SV_Target
            {
                float progress=_Phase;
                float t=saturate(progress/.64)+max(0,progress-.64)*.25;
                float alpha=smoothstep(0,.15,progress)*(1-smoothstep(.835,1,progress))*i.alpha;
                float settle=smoothstep(.58,.80,progress);
                float2 p=(i.uv-_View.yz)*float2(max(_View.x,1.24),1)*2;
                float screen=length(p);
                float2 q=p/(.74+.26*smoothstep(0,.49,t)+.48*settle);
                float r=length(q);
                float a=atan2(q.y,q.x+.00001);
                float3 ink=0;
                float3 tint=ice;
                UNITY_BRANCH if (_Method<.5) { ink=fusion(q,t,r,a); tint=violet; }
                else if (_Method<1.5) { ink=synchro(q,t,r); tint=jade; }
                else if (_Method<2.5) { ink=overlay(q,t,r,a); tint=violet; }
                else if (_Method<3.5) { ink=circuit(q,t,r,a); tint=ice; }
                else if (_Method<4.5) { ink=seal(q,t,r,a); tint=ice; }
                else { ink=pendulum(q,t,r); tint=lerp(rose,ice,smoothstep(-.3,.3,p.x)); }

                float2 drift=spin(p,.17*progress);
                float cloud=field(drift*2.3+float2(-progress,2.6));
                cloud=cloud*.7+field(drift*5.6+cloud)*.3;
                float3 skyColor=float3(.006,.011,.033)+lerp(tint,float3(.14,.13,.44),.54)*cloud*cloud*.31;
                float stars=sky(drift/(1+.36*progress),progress,9)+.64*sky(p/(1+.12*progress),progress,23);
                skyColor+=lerp(tint,1,.75)*stars;
                float band = frac(a*96);
                float rays=hash(float2(floor(a*96),.7));
                float stream=frac(screen*(1.4+rays)+rays*6+progress*2.8);
                skyColor+=tint*spoke(stream)*smoothstep(.78,1,rays)*.26*smoothstep(.23,.85,screen)*halo(band-.5,5);
                float wave=smoothstep(.57,.83,progress);
                float blast=halo(progress-.64,32);
                float core=halo(screen,6.8-3.7*blast)*(.35+1.45*blast);
                float flare=halo(p.y,113)*halo(p.x,1.25)*(.10+.95*blast);
                float ring=wire(screen-(.06+wave*1.74))*(1-wave)*wave;
                float power=smoothstep(.03,.33,progress)*(1-.69*settle);
                if (_Method == 2)
                {
                    float shadow = smoothstep(.265,.35,r / (1-.55*smoothstep(.68,1,t)));
                    skyColor *= shadow;
                    core *= max(shadow,blast);
                }
                float3 c=skyColor+ink*power+lerp(tint,1,.26)*(ring+core+flare);
                c+=float3(.71,.83,1)*blast*.27;
                c*=1-.59*smoothstep(.73,2.03,screen);
                c=1-exp2(-1.88*max(0,c));
                return half4(c*alpha,alpha*.977);
            }
            ENDCG
        }
    }
}
