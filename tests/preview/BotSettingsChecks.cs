using CadDustLab;

static class BotSettingsChecks
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run()
    {
        var physical=new PhysicalInput();var keys=new bool[256];physical.Capture(true);
        keys[0x4b]=true;physical.Sample(keys,100);keys[0x4b]=false;physical.Sample(keys,102);
        keys[0x4f]=true;physical.Sample(keys,104);keys[0x4f]=false;physical.Sample(keys,106);
        var actions=physical.Read(106).Actions;
        Check(actions.Contains(0x4b)&&actions.Contains(0x4f),"Physical K and O presses must reach the game");
        var scene=new Scene(File.ReadAllText("../../assets/training-scene.json"));
        var player=new Player(scene);var game=new Combat(scene,true);game.RestartRound(player);
        game.Step(.02,player,new(Actions:new[]{0x4b})); // K: bot settings
        Check(game.Menu==10,"K must open the bot settings menu");
        var menu=scene.Render(game.Time,player.Camera,game.Snapshot());
        Check(menu.Labels.Any(l=>l.Text.Contains("机器人设置")),"Bot settings must be visible in Chinese");
        game.Step(.02,player,new(Actions:new[]{0x31}));
        Check(game.Bots.Count==1&&game.Bots.Single().IsCt&&!game.MenuOpen,"Choosing 1v1 must leave one opposing bot");
        game.ChangeTeam(Team.CT,player);
        Check(game.Bots.Count==1&&!game.Bots.Single().IsCt,"Team switching must keep a 1v1 balanced");
        game.Step(.02,player,new(Actions:new[]{0x4b}));game.Step(.02,player,new(Actions:new[]{0x33}));
        Check(game.Bots.Count==9&&game.Bots.Count(b=>b.IsCt)==4&&game.Bots.Count(b=>!b.IsCt)==5,"Choosing 5v5 must rebalance both teams");
        var followerPlayer=new Player(scene);followerPlayer.Place(scene,new V(-350,200,64));
        var followGame=new Combat(scene);
        foreach(var bot in followGame.Bots.Where(b=>b.Enemy)){bot.Health=0;bot.DeadAt=1e9;}
        var follower=followGame.Bots.First(b=>!b.Enemy);
        follower.Eye=scene.GroundNear(new V(300,-300,64));follower.Path.Clear();follower.RepathAt=0;
        followGame.Step(.02,followerPlayer,new(Actions:new[]{0x4b}));
        followGame.Step(.02,followerPlayer,new(Actions:new[]{0x34}));
        Check(!followGame.MenuOpen&&followGame.Snapshot().Notice.Contains("跟随"),"The bot menu must enable teammate follow mode");
        followGame.Step(.08,followerPlayer,new());
        Check(follower.Path.Count>0&&(follower.Path.Last()-followerPlayer.Eye).Length<5,"A distant teammate must plan a route to the player");
        Console.WriteLine("BOT SETTINGS CHECKS PASSED");
    }
}
