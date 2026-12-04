using System;
using KitchenRumble.Pvp;
class Program
{
 static int checks;
 static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
 static void Main()
 {
  var r=new MatchRules(new RulesConfig{hitsToDrop=2,ovenSeconds=5,panSeconds=3});
  r.AddStation(0,Ingredient.Bun);r.AddStation(1,Ingredient.Patty);r.AddStation(2,Ingredient.Cheese);r.AddStation(3,Ingredient.Tomato);
  Check(!r.CanAttack(0),"lobby disabled");r.Start();
  Check(r.CompleteKnifeTurn(0,0,new[]{0,1,1,2}).Count==0,"one per target per turn");
  Check(r.Players[0].hits==0 && r.Players[1].hits==1 && r.Players[2].hits==1,"no self hit");
  Check(r.CompleteKnifeTurn(0,0,new[]{1}).Count==0 && r.Players[1].hits==1,"duplicate turn ignored");
  int beef=r.CompleteKnifeTurn(0,1,new[]{1})[0];
  r.CompleteKnifeTurn(0,2,new[]{1});Check(r.Players[1].hits==1 && r.HasOutstanding(1),"full bar can be cut again");
  Check(r.Pickup(2,beef)&&!r.Pickup(3,beef),"unique pickup");
  Check(!r.CanAttack(2)&&!r.PutOnPlate(2,2),"held raw cannot fight or plate");
  Check(!r.PutOnStation(2,0,10)&&r.PutOnStation(2,1,10),"correct appliance only");
  Check(r.Foods[beef].PanProgress(10)==0 && r.Foods[beef].PanProgress(11.5)==.5f && r.Foods[beef].PanProgress(13)==1,"patty browning follows the configured fry time");
  Check(!r.TakeFromStation(3,1,12.9)&&r.TakeFromStation(3,1,13),"timed pickup by opponent");
  Check(!r.PutOnPlate(3,2)&&r.PutOnPlate(3,3),"own plate only");
  Check(!r.HasOutstanding(1)&&r.Players[3].plate[1],"plating frees source");
  int cheese=r.CompleteKnifeTurn(0,3,new[]{2})[0];r.Pickup(2,cheese);
  Check(!r.PutOnPlate(2,2),"raw cheese cannot plate");
  Check(r.DashContact(0,2,0)==cheese&&r.Players[0].held<0,"dash drops but does not steal");
  r.Pickup(2,cheese);Check(r.DashContact(0,2,0)==-1,"same dash cannot repeat");
  Check(r.DashContact(0,1,1,10,90)<0&&r.Players[1].stunUntil==15&&r.IsStunned(1,14.9)&&!r.IsStunned(1,15),"dash stuns for five seconds");
  Check(r.DashContact(0,1,2,12,0)<0&&r.Players[1].stunUntil==15,"downed player is not launched again");
  Check(!r.LiftPlayer(0,2,12)&&r.LiftPlayer(0,1,12)&&r.Players[0].carry==1&&!r.CanAttack(0),"lift a stunned player");
  Check(r.ThrowCarried(0)==1&&r.Players[0].carry<0&&r.Players[1].carriedBy<0&&r.CanAttack(0),"throw the lifted player");
  r.FallOut(2);Check(!r.HasOutstanding(2)&&r.Players[2].held<0,"fall frees held source");
  long turn=10;
  r.Players[1].plate[(int)Ingredient.Tomato]=true;
  foreach(int source in new[]{0,2,3})
  {
   int attacker=source==0?1:0;
   r.CompleteKnifeTurn(attacker,turn++,new[]{source});
   int food=r.CompleteKnifeTurn(attacker,turn++,new[]{source})[0];
   Check(r.Pickup(3,food),"collect missing ingredient");
   if(source==0)
   {
    Check(r.PutOnStation(3,0,20),"bake");
    Check(r.ReleaseFinishedOven(24.99)==-1,"bun stays inside until baked");
    Check(r.ReleaseFinishedOven(25)==food && r.Foods[food].cooked && r.Foods[food].location==Location.Ground,"oven ejects the cooked bun at deadline");
    Check(r.Stations[0].food==-1 && r.ReleaseFinishedOven(25)==-1,"oven empties and cannot eject the same bun twice");
    Check(r.Pickup(3,food),"any player can collect the ejected bun");
   }
   else if(source==2)
   {
    Check(r.PutOnStation(3,2,30) && r.Foods[food].location==Location.Torch,"cheese goes to the torch");
    Check(r.ReleaseFinishedTorch(39.99)<0 && r.ReleaseFinishedTorch(40)==food,"torch finishes at configured time");
    Check(r.Stations[2].food<0 && r.Foods[food].location==Location.Ground && r.Foods[food].cooked && r.Pickup(3,food),"pick up ejected cooked cheese");
   }
   else if(source==3)
   {
    Check(!r.PutOnPlate(3,3),"unwashed tomato cannot plate");
    Check(r.PutOnStation(3,3,60) && r.Foods[food].location==Location.Sink,"tomato goes to the sink");
    Check(r.ReleaseFinishedSink(69.99)<0 && r.ReleaseFinishedSink(70)==food,"sink finishes at configured time");
    Check(r.Stations[3].food<0 && r.Foods[food].location==Location.Ground && r.Foods[food].cooked && r.Pickup(3,food),"pick up washed tomato");
   }
   Check(r.PutOnPlate(3,3),"plate correct ingredient");
  }
  Check(r.Winner<0&&r.Players[3].burgers==1&&r.CanAttack(0),"one burger scores and the round continues");
  foreach(bool layer in r.Players[3].plate)Check(!layer,"finished burger clears the plate");
  Check(r.Players[1].plate[(int)Ingredient.Tomato]&&r.Players[1].burgers==0,"serving leaves the other plate and score intact");
  Check(!r.PutOnPlate(3,3)&&r.Players[3].burgers==1,"duplicate serve cannot earn another credit");
  r.FallOut(3);Check(r.Players[3].burgers==1,"fall keeps the burger count");
  r.Tick(10);r.Tick(309.9);Check(!r.MatchOver&&r.Winner<0,"still inside five minutes");
  r.Tick(310);Check(r.MatchOver&&r.Winner==3&&!r.CanAttack(0)&&!r.Pickup(0,999),"most burgers after five minutes");
  var waste=new MatchRules(new RulesConfig{hitsToDrop=1});waste.Start();
  int scrap=waste.CompleteKnifeTurn(0,1,new[]{2})[0];
  Check(waste.Pickup(1,scrap)&&waste.LoseFood(scrap)&&waste.Players[1].held==-1,"bin removes held food");
  waste.DashContact(0,1,0,5);
  Check(waste.LiftPlayer(0,1,6)&&waste.BinPlayer(1,6)&&waste.Players[0].carry<0,"bin releases carried opponent");
  Check(!waste.CanAttack(1)&&waste.CompleteKnifeTurn(0,2,new[]{1}).Count==0,"binned players cannot fight or be harvested");
  Check(!waste.ReturnFromBin(1,10.99)&&waste.ReturnFromBin(1,11)&&waste.CanAttack(1),"respawn exactly five seconds later");
  var tie=new MatchRules(new RulesConfig{hitsToDrop=2,ovenSeconds=5,panSeconds=3});
  tie.Start();tie.Tick(0);tie.Tick(300);Check(tie.MatchOver&&tie.Winner<0,"equal burgers is a draw");
  var solo=new MatchRules(new RulesConfig{hitsToDrop=1});
  solo.Start(new[]{false,false,false,true});
  Check(solo.CompleteKnifeTurn(3,0,new[]{0,1,2}).Count==3,"practice dummies still supply all three ingredients");
  solo.Tick(0);solo.Tick(300);Check(solo.Winner==3,"solo tomato is the only ranked player even at zero burgers");
  var spread=new MatchRules(new RulesConfig());
  spread.Start(new[]{true,false,false,true});
  spread.Players[1].burgers=9;spread.Players[3].burgers=2;
  spread.Tick(0);spread.Tick(300);Check(spread.Winner==3,"ranking uses occupied slots even when they are not adjacent");
  CheckEventSchedule();
  CheckThrownWeaponHit();
  CheckHarvestDecay();
  CheckHarvestThreshold();
  CheckDefaultKitchenTiming();
  CheckPanFireCooking();
  CheckFrozenSink();
  Console.WriteLine("PASS: "+checks+" authoritative PVP rule checks");
 }
 static void CheckHarvestDecay()
 {
  var rules = new MatchRules(new RulesConfig());
  rules.Start();
  rules.Tick(0);
  for (int turn = 0; turn < 4; turn++)
   rules.CompleteKnifeTurn(0, turn, new[]{1, 1, 2}, 1);
  rules.RegisterWeaponHit(3, 2, 4);
  rules.CompleteKnifeTurn(0, 3, new[]{1}, 5);
  rules.CompleteKnifeTurn(0, 4, new int[0], 5);
  rules.RegisterWeaponHit(1, 1, 5);
  rules.Tick(6);
  var first = rules.Players[1];
  var second = rules.Players[2];
  Check(first.hits == 4 && second.hits == 5, "no meter jumps at the five-second boundary; duplicate contacts count once per turn");
  Check(first.HitsAt(6.125) == 3.625, "a client can render fractional progress between snapshots");
  rules.Tick(6.25);
  Check(first.hits == 3.25 && second.hits == 5, "each target has its own grace period; duplicate swings, misses and self hits never extend it");
  rules.Tick(7);
  Check(first.hits == 1 && second.hits == 5, "idle progress drains linearly at three hits per second");
  Check(first.weaponHits == 4 && first.foodDrops == 0, "decay produces no hit or drop feedback");

  rules.RegisterWeaponHit(3, 1, 7.25);
  Check(first.hits == 1.25 && first.weaponHits == 5, "a valid hit between ticks adds one to the exact remaining fraction");
  rules.Tick(12.25);
  Check(first.hits == 1.25 && second.hits == 0, "a fresh hit grants another full grace period while an unrelated meter drains to zero");
  rules.Tick(12.5);
  Check(first.hits == .5, "decay resumes after the refreshed grace period");
  rules.Tick(20);
  Check(first.hits == 0 && second.hits == 0 && rules.Foods.Count == 0, "a long gap clamps partial progress to zero without dropping food");
 }
 static void CheckHarvestThreshold()
 {
  var rules = new MatchRules(new RulesConfig());
  rules.Start();
  for (int turn = 0; turn < 19; turn++)
   rules.CompleteKnifeTurn(0, turn, new[]{1, 1, 2}, 1);
  Check(rules.Players[1].hits == 19 && rules.Players[2].hits == 19 && rules.Foods.Count == 0,
        "nineteen valid hits produce no food");
  int food = rules.RegisterWeaponHit(3, 1, 6);
  Check(food >= 0 && rules.Foods.Count == 1 && rules.Foods[food].source == 1 && rules.Players[1].hits == 0,
        "the twentieth combined throw and melee hit at exactly five seconds drops one ingredient");
  Check(rules.Players[1].weaponHits == 20 && rules.Players[1].foodDrops == 1, "the harvest finisher emits a single drop");
  rules.RegisterWeaponHit(3, 2, 6.25);
  Check(rules.Players[2].hits == 19.25 && rules.Foods.Count == 1, "decayed progress never rounds up to an early drop");
  rules.RegisterWeaponHit(3, 2, 7);
  Check(rules.Players[2].hits == 0 && rules.Players[2].foodDrops == 1 && rules.Foods.Count == 2,
        "crossing the threshold from fractional progress drops exactly once and empties the meter");
  rules.RegisterWeaponHit(3, 2, 8);
  Check(rules.Players[2].hits == 1 && rules.Foods.Count == 2, "the next harvest starts at one");
 }
 static void CheckDefaultKitchenTiming()
 {
  var rules = new MatchRules(new RulesConfig{hitsToDrop=1});
  rules.Start();
  rules.Tick(0);
  Func<double, int>[] finish = {rules.ReleaseFinishedOven, rules.ReleaseFinishedPan, rules.ReleaseFinishedTorch, rules.ReleaseFinishedSink};
  foreach (Ingredient ingredient in Enum.GetValues(typeof(Ingredient)))
  {
   int source = (int)ingredient;
   int cook = (source + 1) % 4;
   rules.AddStation(source, ingredient);
   int food = rules.RegisterWeaponHit(cook, source, 1);
   Check(rules.Pickup(cook, food) && rules.PutOnStation(cook, source, 1), "place " + ingredient + " on its station");
   Check(finish[source](10.999) < 0 && finish[source](11) == food && rules.Foods[food].cooked,
         ingredient + " takes exactly ten seconds at its default station");
  }
 }
 static void CheckThrownWeaponHit()
 {
  var rules=new MatchRules(new RulesConfig{hitsToDrop=2});
  rules.Start();
  Check(rules.RegisterWeaponHit(0,0)<0 && rules.Players[0].hits==0,"throw never hits the sender");
  Check(rules.RegisterWeaponHit(0,1)<0 && rules.Players[1].hits==1,"throw adds one ordinary hit");
  var drops=rules.CompleteKnifeTurn(2,1,new[]{1});
  Check(drops.Count==1 && rules.Foods[drops[0]].source==1 && rules.Players[1].hits==0,"a swing completes the same ingredient meter");
  rules.CompleteKnifeTurn(2,2,new[]{1});
  int food=rules.RegisterWeaponHit(0,1);
  Check(food>=0 && rules.Foods[food].source==1 && rules.Players[1].hits==0,"a throw completes the same ingredient meter");
  rules.BinPlayer(1,1);
  Check(rules.RegisterWeaponHit(0,1)<0 && rules.Players[1].hits==0,"no thrown hits during respawn");
 }
 static void CheckFrozenSink()
 {
  for(int seed=0;seed<100;seed++)
  {
   var rules=new MatchRules(new RulesConfig{hitsToDrop=1,sinkSeconds=20},new Random(seed));
   rules.Start();rules.Tick(0);rules.AddStation(3,Ingredient.Tomato);rules.AddStation(4,Ingredient.Tomato);
   int tomato=rules.RegisterWeaponHit(0,3);rules.Pickup(0,tomato);rules.PutOnStation(0,3,52);
   rules.Tick(60);
   if(rules.CurrentEvent.kind!=KitchenEventKind.Ice) continue;
   int second=rules.RegisterWeaponHit(0,3);rules.Pickup(0,second);
   Check(!rules.PutOnStation(0,4,65)&&rules.Players[0].held==second,"frozen basin refuses a new tomato");
   rules.Tick(65);rules.Tick(75);
   Check(rules.Foods[tomato].readyAt==102 && rules.ReleaseFinishedSink(77)<0,"frost pauses washing once");
   rules.Tick(90);
   Check(rules.PutOnStation(0,4,90)&&rules.ReleaseFinishedSink(101.99)<0,"thawed sink accepts new food and resumes old wash");
   Check(rules.ReleaseFinishedSink(102)==tomato&&rules.Foods[tomato].cooked,"washed tomato emerges after remaining time");
   return;
  }
  throw new Exception("No seeded ice event available");
 }
 static void CheckPanFireCooking()
 {
  MatchRules rules=null;
  for(int seed=0;seed<100;seed++) {
   rules=new MatchRules(new RulesConfig{hitsToDrop=1,panSeconds=20},new Random(seed));
   rules.Start();rules.Tick(0);rules.Tick(60);
   if(rules.CurrentEvent.kind==KitchenEventKind.PanFire) {
    rules=new MatchRules(new RulesConfig{hitsToDrop=1,panSeconds=20},new Random(seed));
    rules.Start();rules.Tick(0);break;
   }
  }
  rules.AddStation(1,Ingredient.Patty);
  int meat=rules.RegisterWeaponHit(0,1);
  Check(rules.Pickup(0,meat)&&rules.PutOnStation(0,1,53),"patty enters skillet before eruption");
  rules.Tick(60);
  Check(rules.CurrentEvent.kind==KitchenEventKind.PanFire && rules.ScorchPanContents()==meat,"eruption launches the cooking patty");
  Check(rules.ScorchPanContents()==-1&&rules.Foods[meat].charred&&!rules.Foods[meat].cooked&&rules.Stations[1].food<0,"ejection is single and leaves an unusable patty");
  int raw=rules.RegisterWeaponHit(0,1);
  Check(rules.Pickup(0,raw)&&!rules.PutOnStation(0,1,64)&&rules.DropHeld(0)==raw,"hot pan refuses a new patty");
  rules.Tick(90);
  Check(rules.Pickup(0,meat)&&!rules.PutOnPlate(0,0)&&!rules.PutOnStation(0,1,90)&&rules.DropHeld(0)==meat,"charred patty persists and cannot be served or recooked");
  Check(rules.Pickup(0,raw)&&rules.PutOnStation(0,1,90),"skillet resumes normal service");
 }
 static void CheckEventSchedule()
 {
  var seen=new System.Collections.Generic.HashSet<KitchenEventKind>();
  Check(MatchRules.WarningRemaining(0,0)==0,"no warning before the host starts the clock");
  foreach (int start in new[]{60,120,180,240})
  {
   Check(MatchRules.WarningRemaining(300,start-15.001)==0,"quiet before the warning");
   Check(MatchRules.WarningRemaining(300,start-15)==15 && MatchRules.WarningRemaining(300,start-.5)==.5,"15-second warning follows the match clock");
   Check(MatchRules.WarningRemaining(300,start)==0,"warning ends as the event begins");
  }
  Check(MatchRules.WarningRemaining(300,285)==0,"no warning for an unscheduled event");
  for(int seed=0;seed<6;seed++)
  {
   var rules=new MatchRules(new RulesConfig(),new Random(seed));
   rules.Tick(3);
   Check(rules.CurrentEvent.kind==KitchenEventKind.None && rules.RoundEnds==0,"no lobby events or clock");
   rules.Start();rules.Tick(10);rules.Tick(69.999);
   Check(rules.CurrentEvent.kind==KitchenEventKind.None && rules.RoundEnds==310,"quiet opening minute after control begins");
   var picked=new System.Collections.Generic.HashSet<KitchenEventKind>();
   for(int i=1;i<=4;i++)
   {
    double start=10+i*60;
    rules.Tick(start);var e=rules.CurrentEvent;
    Check(e.ordinal==i && e.endsAt==start+30 && e.kind!=KitchenEventKind.None && picked.Add(e.kind),"one distinct event per scheduled minute");
    seen.Add(e.kind);
    rules.Tick(e.endsAt-.01);Check(rules.CurrentEvent.kind==e.kind,"event stable through last countdown second");
    rules.Tick(e.endsAt);Check(rules.CurrentEvent.kind==KitchenEventKind.None,"event clears exactly at deadline");
   }
   Check(picked.Count==4,"four different events per round");
   rules.Tick(280);rules.Tick(309.999);Check(rules.CurrentEvent.kind==KitchenEventKind.None&&!rules.MatchOver,"quiet final thirty seconds");
   rules.Tick(310);Check(rules.MatchOver&&rules.CurrentEvent.kind==KitchenEventKind.None,"no event at results");
  }
  Check(seen.Count==5,"all five kitchen events can be drawn");
 }
}
