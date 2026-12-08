using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
namespace MayhemVR
{
    [Serializable]public sealed class MayhemRoomPreview
    {
        public string id,code,host,stages,themes,players,current,difficulty,arcade;public int free;public bool playing;
        public string Details()=>host+"'s game  /  "+free+" free slots\n"+(playing?"Playing: "+current:"Waiting in lobby")+"  /  "+difficulty+"\n\nSTAGES\n"+stages+"\n\nTHEMES\n"+themes+"\n\nPLAYERS\n"+players;
    }
    public static partial class MayhemRoomDirectory
    {
        static readonly System.Threading.SemaphoreSlim queryGate=new System.Threading.SemaphoreSlim(1,1);
        static readonly System.Diagnostics.Stopwatch queryClock=System.Diagnostics.Stopwatch.StartNew();static double nextQuery;
        static async Task<QueryResponse> Query(QueryLobbiesOptions options)
        {
            await queryGate.WaitAsync();try{int wait=(int)Math.Ceiling(nextQuery-queryClock.Elapsed.TotalMilliseconds);if(wait>0)await Task.Delay(wait);nextQuery=queryClock.Elapsed.TotalMilliseconds+1100;return await LobbyService.Instance.QueryLobbiesAsync(options);}finally{queryGate.Release();}
        }
        public const string BrowserProtocol="MayhemBrowser-v4";
        public static string Clean(string value,int limit=1000)
        {if(string.IsNullOrEmpty(value))return "";var text=new System.Text.StringBuilder();foreach(char c in value)if(c!='<'&&c!='>'&&(!char.IsControl(c)||c=='\n')){text.Append(c);if(text.Length>=limit)break;}return text.ToString();}
        public static Dictionary<string,DataObject> Metadata(MayhemRoomPreview room,bool listed)
        {
            var data=new Dictionary<string,DataObject>();data["browser"]=new DataObject(DataObject.VisibilityOptions.Public,BrowserProtocol,DataObject.IndexOptions.S1);data["free"]=new DataObject(DataObject.VisibilityOptions.Public,room.free.ToString(),DataObject.IndexOptions.N1);data["listed"]=new DataObject(DataObject.VisibilityOptions.Public,listed?"yes":"no",DataObject.IndexOptions.S2);
            foreach(var pair in new[]{("host",room.host),("code",room.code),("stages",room.stages),("themes",room.themes),("players",room.players),("current",room.current),("difficulty",room.difficulty),("arcade",room.arcade),("playing",room.playing?"yes":"no")})data[pair.Item1]=new DataObject(DataObject.VisibilityOptions.Public,Clean(pair.Item2));return data;
        }
        static string Read(Lobby lobby,string key)=>lobby.Data!=null&&lobby.Data.TryGetValue(key,out var data)?Clean(data.Value):"";
        public static MayhemRoomPreview Preview(Lobby lobby)
        {
            if(Read(lobby,"browser")!=BrowserProtocol||Read(lobby,"listed")!="yes"||!int.TryParse(Read(lobby,"free"),out int free)||free<1||free>8)return null;
            return new MayhemRoomPreview{id=lobby.Id,code=Read(lobby,"code"),host=Read(lobby,"host"),stages=Read(lobby,"stages"),themes=Read(lobby,"themes"),players=Read(lobby,"players"),current=Read(lobby,"current"),difficulty=Read(lobby,"difficulty"),arcade=Read(lobby,"arcade"),free=free,playing=Read(lobby,"playing")=="yes"};
        }
        public static async Task<List<MayhemRoomPreview>> Browse()
        {
            var response=await Query(new QueryLobbiesOptions{Count=25,Filters=new List<QueryFilter>{new QueryFilter(QueryFilter.FieldOptions.S1,BrowserProtocol,QueryFilter.OpOptions.EQ),new QueryFilter(QueryFilter.FieldOptions.N1,"0",QueryFilter.OpOptions.GT),new QueryFilter(QueryFilter.FieldOptions.S2,"yes",QueryFilter.OpOptions.EQ)}});
            var result=new List<MayhemRoomPreview>();foreach(var lobby in response.Results){var room=Preview(lobby);if(room!=null&&lobby.LastUpdated.ToUniversalTime()>DateTime.UtcNow.AddSeconds(-60))result.Add(room);}return result;
        }
        public static Task Update(string id,Dictionary<string,DataObject> data)=>LobbyService.Instance.UpdateLobbyAsync(id,new UpdateLobbyOptions{Data=data});
    }
}
