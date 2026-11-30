using CadDustLab;
using System.Text.Json;

static class MoreMapChecks
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

    public static void Run()
    {
        InfernoGeometryAndBombZones();
        foreach(var item in new[]{new[]{"de_inferno","INFERNO","INFERNO","炼狱小镇"},new[]{"de_aztec","AZTEC","AZTEC","阿兹特克"}})
        {
            string id=item[0],path="../../assets/"+id+"-scene.json";
            Check(File.Exists(path),"Missing classic map "+id);
            using var embedded=typeof(Scene).Assembly.GetManifestResourceStream("CadDustLab."+id+"-scene.json");
            Check(embedded is not null,id+": map must be embedded in the module");
            var scene=new Scene(File.ReadAllText(path),true);
            Check(scene.MapId==id,id+": incorrect map identity");
            Check(scene.FaceCount>500&&scene.Navigation.Areas.Count>100,id+": original geometry or navigation is missing");
            Check(scene.TerroristSpawns.Length>=5&&scene.CounterSpawns.Length>=5,id+": five spawns per team required");
            Check(scene.BombSites.Length==2&&(scene.BombSites[0]-scene.BombSites[1]).Length>220,id+": two separate bomb sites required");
            foreach(var spawn in scene.TerroristSpawns.Concat(scene.CounterSpawns))
            {
                Check(scene.CanOccupy(spawn),id+": spawn inside solid geometry");
                Check(scene.Trace(spawn,spawn-new V(0,0,100))<1,id+": spawn has no floor");
            }
            foreach(var spawn in scene.TerroristSpawns)
                Check(scene.Navigation.Path(spawn,scene.CounterSpawns[0]).Count>0,id+": no route between team spawns");
            foreach(var site in scene.BombSites)
                Check(scene.Navigation.Path(scene.TerroristSpawns[0],site).Count>0,id+": bomb site is unreachable");

            var roamingPlayer=new Player(scene);var roaming=new Combat(scene);
            foreach(var bot in roaming.Bots)bot.Enemy=false;
            for(int i=0;i<200;i++)roaming.Step(.05,roamingPlayer,new());
            Check(roaming.Bots.Count(b=>b.Travel>250)>=4,id+": bots cannot move through the map");
            Check(roaming.Bots.All(b=>scene.CanOccupy(b.Eye)),id+": a bot moved into solid geometry");

            var player=new Player(scene);var game=new Combat(scene,true);game.RestartRound(player);
            var view=scene.Render(0,player.Camera,game.Snapshot());
            Check(view.VisibleFaces>0&&view.Polygons.Count>20,id+": original map did not render");
            for(int language=0;language<3;language++)
            {
                game.Handle(KeyActions.LanguageKey);game.Handle(0x31+language);
                var snapshot=game.Snapshot();
                Check(snapshot.MapName.Contains(item[language+1]),id+": scoreboard shows the wrong map name");
                var overview=scene.Render(0,player.Camera,snapshot with{Dead=true,SpectatorMode=2,DeathCamera=false});
                Check(overview.Labels.Any(l=>l.Text.Contains(item[language+1])),id+": spectator overview shows the wrong map");
                Check(overview.Polygons.Count>50,id+": spectator overview is missing map routes");
            }
            foreach(var site in scene.BombSites)
            {
                var planter=new Player(scene);var bomb=new Combat(scene,true,bombMode:true);bomb.RestartRound(planter);
                foreach(var bot in bomb.Bots)bot.BlindedUntil=1e9;
                for(int i=0;i<160;i++)bomb.Step(.02,planter,new());
                planter.Place(scene,site);
                for(int i=0;i<160;i++)bomb.Step(.02,planter,new(Actions:new[]{0x45}));
                Check(bomb.BombStatus==BombState.Planted,id+": bomb cannot be planted at a site");
            }
            Console.WriteLine("CLASSIC MAP PASSED: "+id);
        }
        Console.WriteLine("CLASSIC MAP CHECKS PASSED");
    }

    private static void InfernoGeometryAndBombZones()
    {
        string json=File.ReadAllText("../../assets/de_inferno-scene.json");
        using var document=JsonDocument.Parse(json);
        var scene=new Scene(json,true);
        var failures=new List<string>();
        void Expect(bool ok,string message){if(!ok)failures.Add(message);}
        var door=document.RootElement.GetProperty("faces").EnumerateArray().First(f=>f.GetProperty("id").GetInt32()==8403);
        var point=V.Read(door.GetProperty("points")[0]);
        Expect((point-new V(302,-316,128)).Length<.01,"Rotating door vertices must use the entity origin");
        Expect(scene.Trace(new V(334,-300,200),new V(334,-330,200))<.999,"Rotating door must block point traces at its original position");
        Expect(!scene.CanOccupy(new V(334,-314,200)),"Rotating door must block standing players");
        Expect(!scene.CanOccupy(new V(334,-314,200),duck:true),"Rotating door must block crouching players");
        bool invisibleWallDrawn=document.RootElement.GetProperty("faces").EnumerateArray().Any(f=>f.GetProperty("id").GetInt32()==9315);
        Expect(!invisibleWallDrawn,"Invisible wall must not be drawn as an opaque block");
        Expect(scene.Trace(new V(128,448,160),new V(64,448,160))<.999,"Invisible wall must retain its collision");

        bool PlantAt(V position,bool crouched)
        {
            var player=new Player(scene);var game=new Combat(scene,true,bombMode:true);game.RestartRound(player);
            foreach(var bot in game.Bots)bot.BlindedUntil=1e9;
            for(int i=0;i<160;i++)game.Step(.02,player,new());
            player.Place(scene,position);
            if(crouched)player.Move(scene,0,0,false,.02,duck:true);
            if(crouched&&!player.Crouched)throw new Exception("Bomb-zone fixture could not crouch");
            for(int i=0;i<160;i++)game.Step(.02,player,new(Actions:new[]{0x45}));
            return game.BombStatus==BombState.Planted;
        }
        Expect(PlantAt(new V(1962.5,212.5,224.03),false),"Standing player must plant at the edge of Inferno B");
        Expect(PlantAt(new V(1962.5,212.5,224.03),true),"Crouching player must plant at the edge of Inferno B");
        Expect(!PlantAt(new V(262.5,2975,224.03),false),"Player outside Inferno A must not plant");
        Expect(!PlantAt(new V(262.5,2975,224.03),true),"Crouching player outside Inferno A must not plant");
        if(failures.Count>0)throw new Exception(string.Join("\n",failures));
    }
}
