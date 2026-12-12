# Adventure Game
Hello! If you're reading this, it's because you listened and decided to come see how you're supposed to build and run the game.
C# text adventure for COMP2400. Hi Bruckman! (This is my professor, he has a fluctuating sense of humor but he's otherwise great.)

The grey text below is what you have to copy and paste in a terminal in order to be able to utilize this.

## Build and run
```
git clone https://github.com/OfficialCritikal/AdventureGame.git     //this clones it
cd AdventureGame                                                    //this opens directory
dotnet restore                                                     //This downloads any required packages and dependencies if needed, then stores them in cache
dotnet build                                                        //This compiles it
dotnet test                                                         //This tests that it compiled good
dotnet run --project src/Adventure_Game                             //This runs the game
```
