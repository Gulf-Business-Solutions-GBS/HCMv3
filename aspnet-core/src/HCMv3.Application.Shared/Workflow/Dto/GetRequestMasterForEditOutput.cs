namespace HCMv3.Workflow.Dto;

public class GetRequestMasterForEditOutput
{
    public CreateOrEditRequestMasterDto RequestMaster { get; set; }

    /// <summary>
    /// The number of steps on the chain, for display. Calculated from the steps themselves, so it is read
    /// here and never sent back.
    /// </summary>
    public int WorkflowSteps { get; set; }
}
