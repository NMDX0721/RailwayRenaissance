using System;
if(Array.IndexOf(args,"--freeze")>=0){FrozenUnseen.Freeze();return;}
if(Array.IndexOf(args,"--test")>=0){FrozenUnseen.Run();return;}
Console.WriteLine("use --freeze or --test");
