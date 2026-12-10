using UnityEngine;
namespace MayhemVR
{
    /// <summary>
    /// Sounds made in code (the project has no audio files): background music loops in a few styles, a car engine
    /// loop and short beeps. Everything is generated once and kept.
    /// </summary>
    public static class MayhemSynth
    {
        const int Rate=22050;
        public enum Style{Lobby,Action,Race,Sports,Stealth}
        static readonly AudioClip[] music=new AudioClip[5];static AudioClip engine,beep,go,thump;
        static float Hz(int midi)=>440f*Mathf.Pow(2,(midi-69)/12f);
        static float Tri(float phase){phase-=Mathf.Floor(phase);return 4*Mathf.Abs(phase-.5f)-1;}
        static float Square(float phase){phase-=Mathf.Floor(phase);return phase<.5f?1:-1;}
        static System.Random noise=new System.Random(7);
        static float Noise()=>(float)(noise.NextDouble()*2-1);
        /// <summary>An 8-bar loop: soft bass, arpeggio, kick and hi-hat. Quiet and repetitive on purpose.</summary>
        // The loops are ~20 s of samples each: they are synthesised on a worker thread (pure maths, no Unity calls)
        // and only turned into an AudioClip on the main thread, so changing mode doesn't hitch the headset.
        static readonly System.Threading.Tasks.Task<float[]>[] musicJobs=new System.Threading.Tasks.Task<float[]>[5];
        /// <summary>Starts synthesising every music style in the background (call once at startup).</summary>
        public static void Prewarm(){for(int i=0;i<music.Length;i++)Music((Style)i);}
        /// <summary>The loop for this style, or null while it is still being synthesised (ask again next frame).</summary>
        public static AudioClip Music(Style style)
        {
            int index=(int)style;if(music[index]!=null)return music[index];
            if(musicJobs[index]==null){var noise=new System.Random(7+index);musicJobs[index]=System.Threading.Tasks.Task.Run(()=>MusicData(style,noise));return null;}
            if(!musicJobs[index].IsCompleted)return null;
            if(musicJobs[index].IsFaulted){musicJobs[index]=null;return null;}
            var data=musicJobs[index].Result;var clip=AudioClip.Create("Music "+style,data.Length,1,Rate,false);clip.SetData(data,0);music[index]=clip;return clip;
        }
        static float[] MusicData(Style style,System.Random noise)
        {
            float bpm;int root;int[] scale;int[][] chords;float drums,lead;
            switch(style)
            {
                case Style.Action:bpm=126;root=45;scale=new[]{0,2,3,5,7,8,10};chords=new[]{new[]{0,3,7},new[]{8,12,15},new[]{3,7,10},new[]{10,14,17}};drums=1;lead=.8f;break; // A minor, driving
                case Style.Race:bpm=140;root=50;scale=new[]{0,2,4,5,7,9,11};chords=new[]{new[]{0,4,7},new[]{-2,2,5},new[]{5,9,12},new[]{7,11,14}};drums=1.1f;lead=.9f;break; // D major, fast
                case Style.Sports:bpm=118;root=48;scale=new[]{0,2,4,5,7,9,11};chords=new[]{new[]{0,4,7},new[]{9,12,16},new[]{5,9,12},new[]{7,11,14}};drums=.9f;lead=.9f;break; // C major, bouncy
                case Style.Stealth:bpm=104;root=43;scale=new[]{0,2,3,5,7,8,10};chords=new[]{new[]{0,3,7},new[]{0,3,8},new[]{-2,2,5},new[]{-5,-1,2}};drums=.6f;lead=.55f;break; // G minor, sneaky
                default:bpm=96;root=48;scale=new[]{0,2,4,5,7,9,11};chords=new[]{new[]{0,4,7},new[]{-3,0,4},new[]{5,9,12},new[]{7,11,14}};drums=.45f;lead=.6f;break; // lobby, relaxed
            }
            float beat=60f/bpm;int bars=8;int length=(int)(Rate*beat*4*bars);var data=new float[length];
            for(int bar=0;bar<bars;bar++)
            {
                var chord=chords[bar%chords.Length];
                for(int step=0;step<8;step++) // eighth notes
                {
                    int start=(int)(Rate*beat*(bar*4+step*.5f));int size=(int)(Rate*beat*.5f);
                    // Bass on every beat, octave jump on the off-beat of beats 2 and 4.
                    if(step%2==0||step==3||step==7){float f=Hz(root-12+chord[0]+(step==3||step==7?12:0));Tone(data,start,(int)(size*(step%2==0?1.6f:.9f)),f,.16f,true);}
                    // Arpeggio: up and down the chord, one octave higher on the second half of the bar.
                    int note=chord[(step<4?step:7-step)%3]+(step>=4?12:0);Tone(data,start,(int)(size*.85f),Hz(root+12+note),.075f*lead,false);
                    // A little melody every other bar.
                    if(bar%2==1&&step%3==0){int degree=(bar*3+step)%scale.Length;Tone(data,start,(int)(size*1.8f),Hz(root+24+scale[degree]),.05f*lead,false);}
                    // Drums: kick on beats 1 and 3, hat on off-beats, snare-ish noise on 2 and 4.
                    if(step==0||step==4)Kick(data,start,.32f*drums);
                    if(step%2==1)Hat(data,start,.035f*drums,noise);
                    if(step==2||step==6)Snare(data,start,.09f*drums,noise);
                }
            }
            float peak=0;foreach(var s in data)peak=Mathf.Max(peak,Mathf.Abs(s));if(peak>0){float k=.7f/peak;for(int i=0;i<data.Length;i++)data[i]*=k;}
            return data;
        }
        static void Tone(float[] data,int start,int size,float frequency,float volume,bool bass)
        {
            float phase=0;for(int i=0;i<size&&start+i<data.Length;i++)
            {
                float t=(float)i/size;float env=Mathf.Min(1,i/(Rate*.008f))*Mathf.Pow(1-t,bass?1.2f:2f);phase+=frequency/Rate;
                data[start+i]+=(bass?(Tri(phase)*.7f+Square(phase)*.12f):Tri(phase)*.8f+Mathf.Sin(phase*2*Mathf.PI*2)*.2f)*env*volume;
            }
        }
        static void Kick(float[] data,int start,float volume){int size=(int)(Rate*.16f);float phase=0;for(int i=0;i<size&&start+i<data.Length;i++){float t=(float)i/size;phase+=Mathf.Lerp(120,45,Mathf.Sqrt(t))/Rate;data[start+i]+=Mathf.Sin(phase*2*Mathf.PI)*(1-t)*(1-t)*volume;}}
        static void Hat(float[] data,int start,float volume,System.Random rng){int size=(int)(Rate*.03f);float last=0;for(int i=0;i<size&&start+i<data.Length;i++){float n=(float)(rng.NextDouble()*2-1);float high=n-last;last=n;data[start+i]+=high*(1-(float)i/size)*volume;}}
        static void Snare(float[] data,int start,float volume,System.Random rng){int size=(int)(Rate*.12f);for(int i=0;i<size&&start+i<data.Length;i++){float t=(float)i/size;data[start+i]+=((float)(rng.NextDouble()*2-1)*.8f+Mathf.Sin(i*2*Mathf.PI*190f/Rate)*.4f)*Mathf.Pow(1-t,3)*volume;}}
        /// <summary>A seamless engine loop; play it with pitch about 0.6 (idle) to 2 (flat out).</summary>
        public static AudioClip Engine()
        {
            if(engine!=null)return engine;int length=Rate;var data=new float[length];float baseHz=55; // one second, whole number of cycles
            for(int i=0;i<length;i++){float p=i*baseHz/Rate;data[i]=(Square(p)*.35f+Tri(p*2)*.35f+Mathf.Sin(p*6*Mathf.PI)*.15f)*(0.85f+.15f*Mathf.Sin(p*Mathf.PI*.5f))+Noise()*.06f;}
            for(int pass=0;pass<2;pass++){float last=data[length-1];for(int i=0;i<length;i++){last=Mathf.Lerp(last,data[i],.35f);data[i]=last;}}
            engine=AudioClip.Create("Car engine",length,1,Rate,false);engine.SetData(data,0);return engine;
        }
        /// <summary>Countdown beep (go=false) or the higher, longer GO beep.</summary>
        public static AudioClip Beep(bool isGo)
        {
            if(isGo&&go!=null)return go;if(!isGo&&beep!=null)return beep;
            float seconds=isGo?.55f:.22f,frequency=isGo?1320:660;int length=(int)(Rate*seconds);var data=new float[length];
            for(int i=0;i<length;i++){float t=(float)i/length;data[i]=(Square(i*frequency/Rate)*.25f+Mathf.Sin(i*2*Mathf.PI*frequency/Rate)*.5f)*Mathf.Min(1,i/(Rate*.005f))*(1-t*t)*.5f;}
            var clip=AudioClip.Create(isGo?"Race GO":"Race beep",length,1,Rate,false);clip.SetData(data,0);if(isGo)go=clip;else beep=clip;return clip;
        }
        /// <summary>A dull crash for the car hitting something.</summary>
        public static AudioClip Thump()
        {
            if(thump!=null)return thump;int length=(int)(Rate*.3f);var data=new float[length];float last=0;
            for(int i=0;i<length;i++){float t=(float)i/length;last=Mathf.Lerp(last,Noise(),.12f);data[i]=(last*1.6f+Mathf.Sin(i*2*Mathf.PI*70f/Rate)*.5f)*Mathf.Pow(1-t,3)*.7f;}
            thump=AudioClip.Create("Car crash",length,1,Rate,false);thump.SetData(data,0);return thump;
        }
    }
    public sealed partial class MayhemGame
    {
        const string MusicVolumeKey="PolyMayhem.MusicVolume.v1";
        AudioSource musicSource;int musicStyle=-1;float musicFade=1;
        /// <summary>Music volume, 0 to 1 in quarter steps (menu: SOUND).</summary>
        public float MusicVolume{get;private set;}=.5f;
        public void AdjustMusicVolume(float delta){MusicVolume=Mathf.Clamp01(MusicVolume+delta);PlayerPrefs.SetFloat(MusicVolumeKey,MusicVolume);PlayerPrefs.Save();}
        MayhemSynth.Style WantedMusic()
        {
            if(AtMainMenu)return MayhemSynth.Style.Lobby;var mission=CurrentMission;
            if(MayhemRules.IsRace(mission))return MayhemSynth.Style.Race;
            if(mission==MayhemMission.Football)return MayhemSynth.Style.Sports;
            if(mission==MayhemMission.HiddenFlag||mission==MayhemMission.Sabotage)return MayhemSynth.Style.Stealth;
            return MayhemSynth.Style.Action;
        }
        /// <summary>Background music: a loop for the lobby and one per kind of game, cross-faded when it changes.</summary>
        void TickMusic()
        {
            if(musicSource==null){MusicVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey,.5f));musicSource=Child("Music").AddComponent<AudioSource>();musicSource.playOnAwake=false;musicSource.loop=true;musicSource.spatialBlend=0;musicSource.priority=0;MayhemSynth.Prewarm();}
            int wanted=(int)WantedMusic();
            if(wanted!=musicStyle){musicFade=Mathf.MoveTowards(musicFade,0,Time.unscaledDeltaTime*1.5f);if(musicFade<=0||!musicSource.isPlaying){var clip=MayhemSynth.Music((MayhemSynth.Style)wanted);if(clip!=null){musicStyle=wanted;musicSource.clip=clip;musicSource.Play();}else if(musicSource.isPlaying&&musicFade<=0)musicSource.Stop();}}
            else musicFade=Mathf.MoveTowards(musicFade,1,Time.unscaledDeltaTime*.8f);
            musicSource.volume=.22f*MusicVolume*musicFade;
        }
    }
}
