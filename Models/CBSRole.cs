using System.ComponentModel.DataAnnotations;

namespace UserRequest.Models
{
    public enum CBSRole
    {
        [Display(Name = "Branch Manager")]
        BranchManager,
        
        [Display(Name = "Audit and Risk Senior Officer")]
        AuditAndRiskSeniorOfficer,
        
        [Display(Name = "Customer Service Officer")]
        CustomerServiceOfficer,
        
        [Display(Name = "Customer Relation Officer")]
        CustomerRelationOfficer,
        
        [Display(Name = "Cashier")]
        Cashier,
        
        [Display(Name = "Customer Service Manager")]
        SeniorCashier,
        
        [Display(Name = "Accountant")]
        Accountant,
        
        [Display(Name = "Senior Accountant")]
        SeniorAccountant,
        
        [Display(Name = "Loan Officer")]
        LoanOfficer
        
    }
}