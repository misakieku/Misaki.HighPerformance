namespace Misaki.HighPerformance.Jobs;

public enum WorkerThreadState
{
    Idle,       // Blocked on semaphore, no work available
    Spinning,   // SpinWait loop, actively looking for work
    Executing,  // Executing a job
    Waiting,    // Blocked waiting on a JobHandle barrier
}
