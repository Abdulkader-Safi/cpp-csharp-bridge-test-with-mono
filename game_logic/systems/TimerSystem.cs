using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        public static void TimerSystem(World world)
        {
            List<int> entities = world.Query(typeof(Timer));
            foreach (int e in entities)
            {
                var timer = world.GetComponent<Timer>(e);
                if (timer.Finished && !timer.Repeat) continue;

                timer.Elapsed += world.DeltaTime;
                if (timer.Elapsed >= timer.Duration)
                {
                    timer.Finished = true;
                    if (timer.Repeat)
                        timer.Elapsed -= timer.Duration;
                }
            }
        }
    }
}
