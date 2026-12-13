namespace ApiGateway.Exceptions;

public class SubmissionNotCreatedException : Exception
{
    public SubmissionNotCreatedException() : base("Submission was rejected before creation") { }
}
