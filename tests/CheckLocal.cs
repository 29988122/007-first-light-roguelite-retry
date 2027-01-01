// SPDX-License-Identifier: GPL-3.0-or-later
// Optional read-only diagnostic on a Windows PC with Steam. No account identifiers in output.
using System;
class CheckLocal {
    public static int Main(){
        Game.Discover();
        Game.RequireUser();
        bool match=Game.ReferenceBuild(),api=Game.Matches(System.IO.Path.Combine(Game.Retail,"steam_api64.dll"),Game.Api);
        Console.WriteLine("Steam account detected. Game build matches: {0}. Steam library matches: {1}.",match,api);
        Console.WriteLine("This package installed: {0}. Running game detected: {1}.", Install.Valid(Game.Retail),Game.Pid()>0);
        return match&&api?0:1;
    }
}
