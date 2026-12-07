using System.Collections.Generic;
using UnityEngine;

// Finds a walking route around obstacles (trucks, barriers, walls) using A* on an invisible grid.
// No setup needed: instead of baking a map, each grid cell is tested on demand with a physics
// overlap check ("would the enemy's body fit here?"), so moving or new objects just work.
//
// A* in short: keep a list of cells to explore ("open"), always expand the one with the lowest
// (distance walked so far + straight-line guess to the goal). That explores toward the goal first
// and finds the shortest route without searching the whole map.
public static class Pathfinder
{
    // Reused between searches so pathfinding doesn't create garbage every time
    private static readonly Dictionary<Vector2Int, bool> walkableCache = new Dictionary<Vector2Int, bool>();
    private static readonly Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();
    private static readonly Dictionary<Vector2Int, float> costSoFar = new Dictionary<Vector2Int, float>();
    private static readonly List<(float priority, Vector2Int cell)> openHeap = new List<(float, Vector2Int)>();
    private static readonly List<Collider2D> overlaps = new List<Collider2D>();
    private static readonly List<Vector2> rawPath = new List<Vector2>();

    private static readonly Vector2Int[] neighbours =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
    };

    // Fills 'result' with waypoints from start to goal (not including start).
    // If the goal can't be reached (e.g. the player is pressed against a wall where the guard
    // doesn't fit), the path leads to the reachable cell closest to it.
    // bodyOffset/bodySize: the enemy's solid collider relative to its position.
    // Returns false if no useful path was found.
    public static bool FindPath(Vector2 start, Vector2 goal, Vector2 bodyOffset, Vector2 bodySize,
                                Transform self, float cellSize, int maxNodes, List<Vector2> result)
    {
        result.Clear();
        walkableCache.Clear();
        cameFrom.Clear();
        costSoFar.Clear();
        openHeap.Clear();

        Vector2Int startCell = ToCell(start, cellSize);
        Vector2Int goalCell = ToCell(goal, cellSize);

        // The start counts as walkable even if the enemy is touching a wall right now
        walkableCache[startCell] = true;
        costSoFar[startCell] = 0f;
        Push(0f, startCell);

        Vector2Int bestCell = startCell;
        float bestDistance = Heuristic(startCell, goalCell);
        int expanded = 0;

        while (openHeap.Count > 0 && expanded < maxNodes)
        {
            Vector2Int current = Pop();
            expanded++;

            if (current == goalCell)
            {
                bestCell = current;
                break;
            }

            // Remember the closest cell so far, in case the goal turns out to be unreachable
            float distance = Heuristic(current, goalCell);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestCell = current;
            }

            for (int i = 0; i < neighbours.Length; i++)
            {
                Vector2Int step = neighbours[i];
                Vector2Int next = current + step;

                if (!IsWalkable(next, cellSize, bodyOffset, bodySize, self))
                {
                    continue;
                }

                // Diagonal steps: both side cells must be free too, or the enemy would cut the
                // corner of an obstacle and get caught on it
                bool diagonal = step.x != 0 && step.y != 0;
                if (diagonal && (!IsWalkable(new Vector2Int(current.x + step.x, current.y), cellSize, bodyOffset, bodySize, self) ||
                                 !IsWalkable(new Vector2Int(current.x, current.y + step.y), cellSize, bodyOffset, bodySize, self)))
                {
                    continue;
                }

                float newCost = costSoFar[current] + (diagonal ? 1.4142f : 1f);
                if (!costSoFar.TryGetValue(next, out float oldCost) || newCost < oldCost)
                {
                    costSoFar[next] = newCost;
                    cameFrom[next] = current;
                    Push(newCost + Heuristic(next, goalCell), next);
                }
            }
        }

        if (bestCell == startCell)
        {
            return false;   // Couldn't get any closer than where we are
        }

        // Walk backwards from the end cell to the start to rebuild the route
        rawPath.Clear();
        Vector2Int cell = bestCell;
        while (cell != startCell)
        {
            rawPath.Add(ToWorld(cell, cellSize));
            cell = cameFrom[cell];
        }
        rawPath.Reverse();

        // Finish exactly on the goal (not the middle of its cell) when it was reached
        if (bestCell == goalCell)
        {
            rawPath[rawPath.Count - 1] = goal;
        }

        result.AddRange(rawPath);
        return true;
    }

    // Would the enemy's body fit with its position in the middle of this cell?
    private static bool IsWalkable(Vector2Int cell, float cellSize, Vector2 bodyOffset, Vector2 bodySize, Transform self)
    {
        if (walkableCache.TryGetValue(cell, out bool cached))
        {
            return cached;
        }

        Vector2 center = ToWorld(cell, cellSize) + bodyOffset;
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        // A little padding keeps the route from hugging walls
        int count = Physics2D.OverlapBox(center, bodySize + Vector2.one * 0.1f, 0f, filter, overlaps);

        bool walkable = true;
        for (int i = 0; i < count; i++)
        {
            if (Obstacles.IsBlocking(overlaps[i], self))
            {
                walkable = false;
                break;
            }
        }

        walkableCache[cell] = walkable;
        return walkable;
    }

    private static Vector2Int ToCell(Vector2 position, float cellSize)
    {
        return new Vector2Int(Mathf.FloorToInt(position.x / cellSize), Mathf.FloorToInt(position.y / cellSize));
    }

    private static Vector2 ToWorld(Vector2Int cell, float cellSize)
    {
        return new Vector2((cell.x + 0.5f) * cellSize, (cell.y + 0.5f) * cellSize);
    }

    // Straight-line guess of the remaining cost, allowing diagonal moves ("octile distance")
    private static float Heuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
    }

    // ---- Binary heap: a list kept "half sorted" so the lowest priority is always at index 0.
    // Much faster than searching the whole open list every step. ----

    private static void Push(float priority, Vector2Int cell)
    {
        openHeap.Add((priority, cell));
        int i = openHeap.Count - 1;
        while (i > 0)
        {
            int parent = (i - 1) / 2;
            if (openHeap[parent].priority <= openHeap[i].priority)
            {
                break;
            }
            (openHeap[parent], openHeap[i]) = (openHeap[i], openHeap[parent]);
            i = parent;
        }
    }

    private static Vector2Int Pop()
    {
        Vector2Int top = openHeap[0].cell;
        int last = openHeap.Count - 1;
        openHeap[0] = openHeap[last];
        openHeap.RemoveAt(last);

        int i = 0;
        while (true)
        {
            int left = i * 2 + 1;
            int right = left + 1;
            int smallest = i;
            if (left < openHeap.Count && openHeap[left].priority < openHeap[smallest].priority) smallest = left;
            if (right < openHeap.Count && openHeap[right].priority < openHeap[smallest].priority) smallest = right;
            if (smallest == i)
            {
                break;
            }
            (openHeap[smallest], openHeap[i]) = (openHeap[i], openHeap[smallest]);
            i = smallest;
        }
        return top;
    }
}
