using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace MayhemVR
{
    public enum MayhemFeedbackKind {Start,Hit,Destroyed,Pickup,Hurt,Down,Respawn,Paddle,Bounce,Goal,Wave,Breach,Ambush,Objective,Finish}
    [Serializable]public sealed class MayhemFeedbackEvent
    {public int serial,kind,hand=-1,amount;public ulong actor=ulong.MaxValue,subject=ulong.MaxValue;public Vector3 position;public float time;}
    public sealed partial class MayhemMatch
    {
        readonly List<MayhemFeedbackEvent> feedback=new List<MayhemFeedbackEvent>();int feedbackSerial;
        public void Cue(MayhemFeedbackKind kind,Vector3 position,ulong actor=ulong.MaxValue,ulong subject=ulong.MaxValue,int hand=-1,int amount=0)
        {feedback.Add(new MayhemFeedbackEvent{serial=++feedbackSerial,kind=(int)kind,position=position,actor=actor,subject=subject,hand=hand,amount=amount,time=Time.unscaledTime});if(feedback.Count>96)feedback.RemoveAt(0);}
        public MayhemFeedbackEvent[] Feedback=>feedback.ToArray();
        public IReadOnlyList<MayhemFeedbackEvent> FeedbackEntries=>feedback;
        void ClearFeedback(){feedback.Clear();feedbackSerial=0;}
    }
    public sealed partial class MayhemGame
    {
        AudioClip paddleClip,bounceClip,pickupClip,damageClip,downClip,goalClip,startClip,alarmClip,waveClip;
        Canvas feedbackCanvas;Image feedbackDot;readonly List<Image> hurtEdges=new List<Image>();Text feedbackCaption;float dotUntil,hurtUntil,captionUntil,nextImpactSound;int feedbackCursor;
        void CreateFeedback()
        {
            paddleClip=Tone("Soft paddle pop",145,.12f,-90);bounceClip=Tone("Beach ball bounce",90,.09f,-55);pickupClip=Tone("Pickup chime",680,.2f,-520);damageClip=Tone("Shield crack",170,.13f,120);downClip=Tone("Knockout",360,.45f,290);goalClip=Tone("Goal celebration",620,.6f,-650);startClip=Tone("Round start",530,.2f,-320);alarmClip=Tone("Objective alarm",280,.3f,100);waveClip=Tone("Wave incoming",220,.35f,-360);
            var go=new GameObject("Combat feedback",typeof(RectTransform),typeof(Canvas));go.layer=5;go.transform.SetParent(player.View,false);feedbackCanvas=go.GetComponent<Canvas>();feedbackCanvas.renderMode=RenderMode.WorldSpace;feedbackCanvas.sortingOrder=12;
            var rect=go.GetComponent<RectTransform>();rect.localScale=Vector3.one*.002f;rect.localPosition=new Vector3(0,0,2.4f);rect.sizeDelta=new Vector2(1200,900);
            feedbackDot=HudImage(go.transform,"Hit confirmation",Vector2.zero,new Vector2(12,12),Color.clear);
            feedbackCaption=HudText(go.transform,"Objective feedback",new Vector2(0,-100),new Vector2(700,75),30,Color.white);
            hurtEdges.Add(HudImage(go.transform,"Damage top",new Vector2(0,430),new Vector2(1200,35),Color.clear));hurtEdges.Add(HudImage(go.transform,"Damage bottom",new Vector2(0,-430),new Vector2(1200,35),Color.clear));hurtEdges.Add(HudImage(go.transform,"Damage left",new Vector2(-585,0),new Vector2(35,900),Color.clear));hurtEdges.Add(HudImage(go.transform,"Damage right",new Vector2(585,0),new Vector2(35,900),Color.clear));
            foreach(Transform child in go.transform)child.gameObject.layer=5;go.SetActive(false);
        }
        void Notice(string text,Color color){feedbackCaption.text=text;feedbackCaption.color=color;captionUntil=Time.unscaledTime+1.4f;}
        float lastHurtAlpha=-1;
        void ProcessFeedback()
        {
            IReadOnlyList<MayhemFeedbackEvent> entries=Match!=null?Match.FeedbackEntries:networkClient?clientFeedback:null;float clock=IsAuthority?Time.unscaledTime:remote?.match?.clock??Time.unscaledTime;
            // Entries are in serial order: nothing new since last frame means nothing to scan.
            if(entries!=null&&entries.Count>0&&entries[entries.Count-1].serial>feedbackCursor)for(int eventIndex=0;eventIndex<entries.Count;eventIndex++)
            {
                var entry=entries[eventIndex];
                if(entry.serial<=feedbackCursor)continue;feedbackCursor=entry.serial;if(clock-entry.time>3)continue;
                var kind=(MayhemFeedbackKind)entry.kind;bool mine=entry.actor==LocalId,victim=entry.subject==LocalId;
                switch(kind)
                {
                    case MayhemFeedbackKind.Start:Play(startClip,1);break;
                    case MayhemFeedbackKind.Hit:if(mine){dotUntil=Time.unscaledTime+.12f;feedbackDot.color=Color.green;if(entry.hand>=0)player.PulseHand(entry.hand,.18f,.035f);}break;
                    case MayhemFeedbackKind.Destroyed:if(networkClient)Burst(entry.position);if(!mine)PlayAt(hitClip,entry.position,.6f);if(mine){if(Time.unscaledTime>=nextImpactSound){Play(hitClip,.8f);nextImpactSound=Time.unscaledTime+.06f;}dotUntil=Time.unscaledTime+.22f;feedbackDot.color=gold;if(entry.hand>=0)player.PulseHand(entry.hand,.35f,.07f);}break;
                    case MayhemFeedbackKind.Pickup:if(mine){Play(pickupClip,1);Notice(entry.amount==-2?"Shield +5":entry.amount<0?"Life restored":entry.amount>=100?RacePickupText(entry.amount-100):"Weapon collected",Color.cyan);player.PulseHand(1,.25f,.08f);}break;
                    case MayhemFeedbackKind.Hurt:if(victim){Play(damageClip,1);hurtUntil=Time.unscaledTime+.23f;player.PulseHand(-1,.5f,.12f);}break;
                    case MayhemFeedbackKind.Down:if(victim){Play(downClip,1);Notice("Knocked out",Color.red);}break;
                    case MayhemFeedbackKind.Respawn:if(victim){Play(startClip,1.2f);Notice("Back in action",Color.cyan);}break;
                    case MayhemFeedbackKind.Paddle:if(mine)Play(paddleClip,1);else PlayAt(paddleClip,entry.position,1);if(mine){player.PulseHand(entry.hand,.4f,.06f);dotUntil=Time.unscaledTime+.16f;feedbackDot.color=Color.cyan;}break;
                    case MayhemFeedbackKind.Bounce:PlayAt(bounceClip,entry.position,.9f);break;
                    case MayhemFeedbackKind.Goal:Play(goalClip,1);Notice("GOAL!",gold);player.PulseHand(-1,.35f,.15f);break;
                    case MayhemFeedbackKind.Wave:Play(waveClip,1);Notice("Wave "+entry.amount,Color.cyan);break;
                    case MayhemFeedbackKind.Breach:Play(alarmClip,1);Notice("Fence breached!",Color.red);break;
                    case MayhemFeedbackKind.Ambush:Play(alarmClip,1);Notice("Convoy ambush!",gold);break;
                    case MayhemFeedbackKind.Finish:
                        bool complete=Match?.Complete??remote?.match?.complete??false;bool team=(Match?.TeamMode??MayhemRules.TeamPlay((MayhemMission)(remote?.match?.mission??0),true,remote?.match?.teamDeathmatch==true));
                        bool won=complete&&(SelectedMode==MayhemRoomMode.Cooperative||entry.amount>=0&&LocalFighter!=null&&(team?LocalFighter.team==entry.amount:(int)LocalId==entry.amount));Play(won?rewardClip:downClip,1);if(won)player.PulseHand(-1,.35f,.16f);break;
                    case MayhemFeedbackKind.Objective:Play(rewardClip,1.1f);Notice("Objective destroyed",gold);break;
                }
            }
            feedbackCanvas.gameObject.SetActive(player.IsVR&&!AtMainMenu&&!ResultsActive);feedbackDot.gameObject.SetActive(Time.unscaledTime<dotUntil);feedbackCaption.gameObject.SetActive(Time.unscaledTime<captionUntil);
            float alpha=Mathf.Clamp01((hurtUntil-Time.unscaledTime)/.23f)*.55f;if(alpha!=lastHurtAlpha){lastHurtAlpha=alpha;foreach(var edge in hurtEdges)edge.color=new Color(1,.08f,.04f,alpha);}
        }
        void DrawDesktopFeedback(float width,float height)
        {
            if(ResultsActive)return;
            if(Time.unscaledTime<dotUntil){GUI.color=feedbackDot.color;GUI.DrawTexture(new Rect(width/2-5,height/2-5,10,10),Texture2D.whiteTexture);}
            if(Time.unscaledTime<hurtUntil){GUI.color=new Color(1,.08f,.04f,Mathf.Clamp01((hurtUntil-Time.unscaledTime)/.23f)*.55f);GUI.DrawTexture(new Rect(0,0,width,12),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(0,height-12,width,12),Texture2D.whiteTexture);}
            GUI.color=Color.white;if(Time.unscaledTime<captionUntil)GUI.Label(new Rect(width/2-300,height/2+65,600,45),feedbackCaption.text,bannerStyle);
        }
        void DisposeFeedback(){foreach(var clip in new[]{paddleClip,bounceClip,pickupClip,damageClip,downClip,goalClip,startClip,alarmClip,waveClip})if(clip!=null)MayhemSwarm.DestroyOwned(clip);}
        public void RemoteShotSound(Vector3 position){if(player!=null)PlayAt(shotClip,position,.85f);}
    }
}
