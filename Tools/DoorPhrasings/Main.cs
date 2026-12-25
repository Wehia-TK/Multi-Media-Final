// Measures sentences about doors, facing and roads (report, section 5.2).
// Usage: dotnet run --project Tools/DoorPhrasings -- <set.json> <plain|model> <results.csv>
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;
using SceneSpeak.Core;
static class DoorSet{
 const string Village="add a road; make the road 40 meters long; add 4 houses along the road; rotate house 1 40 degrees; rotate house 2 100 degrees; rotate house 3 250 degrees; rotate house 4 130 degrees; add a car to the right of the road";
 const string OneSide="add a road; make the road 40 meters long; add 4 houses behind the road; add a car to the right of the road";
 static SceneObject R(SceneState s)=>s.Objects.First(o=>o.Type=="street"); static List<SceneObject> H(SceneState s)=>s.Objects.Where(o=>o.Type=="house").ToList(); static SceneObject N(SceneState s,int n)=>H(s).First(o=>o.Number==n);
 static Vec3 Front(SceneObject o)=>new Vec3(0,0,-1).Rotated(o.Yaw); static Vec3 Loc(SceneObject r,Vec3 p)=>(p-r.Position).Rotated(-r.Yaw);
 static Vec3 Near(SceneObject r,Vec3 p){var q=Loc(r,p);q.X=Math.Max(-r.Size.X/2,Math.Min(r.Size.X/2,q.X));q.Z=Math.Max(-r.Size.Z/2,Math.Min(r.Size.Z/2,q.Z));q.Y=0;return q.Rotated(r.Yaw)+r.Position;}
 static double To(SceneObject o,Vec3 p){var d=p-o.Position;double l=Math.Sqrt(d.X*d.X+d.Z*d.Z);var f=Front(o);return l<.01?0:(f.X*d.X+f.Z*d.Z)/l;}
 static bool Same(SceneState s,SceneState b,params int[] but)=>H(b).All(h=>but.Contains(h.Number)||H(s).Any(x=>x.Id==h.Id&&Math.Abs(((x.Yaw-h.Yaw)%360+540)%360-180)<2));
 static double Gap(SceneObject a,SceneObject b)=>Bounds3.FlatGap(a.Bounds,b.Bounds);
 static void Main(string[] a){
  SceneState b0=null,b1=null;{var e=new SceneEngine();foreach(var c in Village.Split(';')){var r=e.Execute(c);if(!r.Ok)Console.WriteLine("setup "+c+" "+r.Message);}b0=e.State;e=new SceneEngine();foreach(var c in OneSide.Split(';')){var r=e.Execute(c);if(!r.Ok)Console.WriteLine("setup "+c+" "+r.Message);}b1=e.State;}
  Console.WriteLine("start: "+string.Join(" ",b0.Objects.Select(o=>$"{o.Name}({o.Position.X:0.#},{o.Position.Z:0.#} y{o.Yaw:0})")));
  bool Face(SceneState s,SceneObject h)=>To(h,Near(R(s),h.Position))>.96;
  var check=new Dictionary<string,Func<SceneState,bool>>{
   ["allface"]=s=>H(s).Count==4&&H(s).All(h=>Face(s,h)),["oneface"]=s=>H(s).Count==4&&Face(s,N(s,1))&&Same(s,b0,1),
   ["walkways"]=s=>H(s).Count==4&&H(s).All(h=>s.Objects.Any(p=>p.Def.Path&&Gap(p,h)<.6&&Gap(p,R(s))<.6)),
   ["tidy"]=s=>H(s).Count==4&&H(s).All(h=>Face(s,h)&&Gap(h,R(s))<6),["sides"]=s=>H(s).Count==4&&H(s).Any(h=>Loc(R(s),h.Position).Z>3)&&H(s).Any(h=>Loc(R(s),h.Position).Z<-3),
   ["longer"]=s=>H(s).Count==4&&R(s).Size.X>R(b0).Size.X+1,
   ["bushes"]=s=>{var h=N(s,1);var l=s.Objects.Where(o=>o.Type=="bush"||o.Type=="plant").Select(o=>Loc(h,o.Position)).ToList();return l.Count>=2&&l.All(p=>-p.Z>h.Size.Z/2&&-p.Z<h.Size.Z/2+2&&Math.Abs(p.X)>.6&&Math.Abs(p.X)<3.5)&&l.Any(p=>p.X<0)&&l.Any(p=>p.X>0);},
   ["atdoor"]=s=>{var h=N(s,1);return s.Objects.Any(o=>o.Type=="person"&&Loc(h,o.Position) is Vec3 p&&-p.Z>h.Size.Z/2&&-p.Z<h.Size.Z/2+3&&Math.Abs(p.X)<1.2);},
   ["around"]=s=>Math.Abs(((N(s,1).Yaw-N(b0,1).Yaw)%360+360)%360-180)<3&&Same(s,b0,1),["mutual"]=s=>To(N(s,1),N(s,2).Position)>.9&&To(N(s,2),N(s,1).Position)>.9,
   ["away"]=s=>H(s).Count==4&&H(s).All(h=>To(h,Near(R(s),h.Position))<-.96),["carface"]=s=>s.Objects.First(o=>o.Type=="car") is SceneObject c&&To(c,N(s,1).Position)>.9&&Same(s,b0)};
  var canon=new Dictionary<string,string>{["allface"]="make the houses face the road",["oneface"]="make house 1 face the road",["walkways"]="add a walkway from the road to each house",["tidy"]="organize the houses",["sides"]="put the houses on both sides of the road",["longer"]="make the road longer",["bushes"]="add a bush on each side of the door of house 1",["atdoor"]="add a person in front of house 1",["around"]="rotate house 1 180 degrees",["mutual"]="make house 1 and house 2 face each other",["away"]="make the houses face away from the road",["carface"]="make the car face house 1"};
  // A sentence that asks for a walkway to one house only is checked for that house.
  int Only(string x){var w=new[]{"one","two","three","four"};var m=System.Text.RegularExpressions.Regex.Matches(x.ToLowerInvariant(),@"\bhouse (?:number )?(one|two|three|four|[1-4])\b").Select(q=>q.Groups[1].Value).Select(q=>int.TryParse(q,out var v)?v:Array.IndexOf(w,q)+1).Distinct().ToList();return m.Count==1&&!System.Text.RegularExpressions.Regex.IsMatch(x.ToLowerInvariant(),@"\b(all|every|each|houses|four|through)\b(?<!house four)")?m[0]:0;}
  BenchCase C(string k,string text)=>new BenchCase{Category="Doors",Setup=k=="sides"?OneSide:Village,Command=text,Check=k=="walkways"&&Only(text)>0?s=>s.Objects.Any(p=>p.Def.Path&&Gap(p,N(s,Only(text)))<.6&&Gap(p,R(s))<.6):check[k]};
  foreach(var k in canon.Keys){var r=Benchmark.Run(C(k,canon[k]));if(!r.Passed)Console.WriteLine("check does not fit: "+k+" "+r.Detail);var none=check[k](k=="sides"?b1:b0);if(none)Console.WriteLine("check passes without doing anything: "+k);}Console.WriteLine("checks validated");
  if(a.Length<2)return;var f=JsonSerializer.Deserialize<Dictionary<string,List<string>>>(File.ReadAllText(a[0]));var all=f.SelectMany(p=>p.Value.Select(x=>(p.Key,C(p.Key,x)))).ToList();
  string Q(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";var plain=all.Select(x=>Benchmark.Run(x.Item2)).ToList();Console.WriteLine($"rules only: {plain.Count(r=>r.Passed)}/{all.Count}, accepted {plain.Count(r=>r.Detail.StartsWith("OK"))}");
  var rows=new List<string>{"goal,command,rules_passed,rules_result,with_model_passed,model_ms,rewrite,with_model_result"};int ok=0,used=0,wrong=0;var ms=new List<double>();var m=new LlmRewriter();if(a[1]=="model")m.Warm().GetAwaiter().GetResult();
  for(int i=0;i<all.Count;i++){BenchRow r=null;if(a[1]=="model"){r=Benchmark.RunWithModel(all[i].Item2,m);if(r.Passed)ok++;else if(r.Detail.StartsWith("OK"))wrong++;if(r.LlmMs>0){used++;ms.Add(r.LlmMs);}}rows.Add($"{all[i].Key},{Q(all[i].Item2.Command)},{plain[i].Passed},{Q(plain[i].Detail)},{r?.Passed},{r?.LlmMs:0},{Q(r?.Rewrite)},{Q(r?.Detail)}");}
  File.WriteAllLines(a[2],rows);if(a[1]=="model")Console.WriteLine($"with local model: {ok}/{all.Count}, wrong but accepted {wrong}, used for {used}, mean {ms.DefaultIfEmpty().Average():0} ms");
 }}
