using Covenant.WorldMemory;
var model = new MemoryModel();
var time = DateTimeOffset.UnixEpoch;
var mine = Guid.NewGuid();
model.Add(new(mine, "mine", "giver", "town", time, "Hidden mine"));
void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
Check(!model.Knows("stranger", mine));
try { model.Share("stranger", "player", mine, time); throw new Exception("Unauthorized sharing"); }
catch (InvalidOperationException) { }
decimal Price(Memory m, IReadOnlyList<Memory> related) => 50 + 15 * (related.Count - 1);
var inquiry = Guid.NewGuid();
model.Ask(inquiry, "player", "merchant", "mine", "town", time);
Check(model.Value("giver", mine, Price) == 50);
model.Share("merchant", "giver", inquiry, time);
Check(model.Value("giver", mine, Price) == 65);
model.Connect("giver", mine, inquiry, "demand");
Check(model.Connections("stranger").Count == 0);
Check(model.Connections("giver").Count == 1);
Check(model.Provenance("giver", inquiry)?.SharedBy == "merchant");
Console.WriteLine("Memory specifications passed.");
