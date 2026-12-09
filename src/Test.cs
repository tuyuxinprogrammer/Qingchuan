using System;
using System.IO;
class Test {
 [STAThread] static void Main(string[] args) {
 foreach(string file in args) {
 var f=Path.GetFullPath(file);
 foreach(var e in Engine.Choices(f)) try {Console.WriteLine(file+" -> "+Engine.ConvertFile(f,Path.GetDirectoryName(f),e,s=>{}));}catch(Exception x){Console.WriteLine(file+" -> "+e+" ERROR "+x.Message);}
 }
 }
}
