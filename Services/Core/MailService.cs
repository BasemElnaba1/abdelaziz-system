using System;
using System.Globalization;
using System.Net.Mail;
using System.Net.Mime;
using HossamFullAuth.ViewModels.ApplicationLog;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Request;

namespace HossamFullAuth.Services.Core
{
    public static class MailService
    {
        public static bool SendMail(string to, string subject, string body)
        {
            bool result = true;
            try
            {

                var client = new SmtpClient
                {
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    EnableSsl = true,
                    UseDefaultCredentials = false,
                    Host = ApplicationService.ReadFromWebConfig("Host"),
                    Port = int.Parse(ApplicationService.ReadFromWebConfig("Port"))
                };

                // setup Smtp authentication
                var credentials =
                    new System.Net.NetworkCredential(ApplicationService.ReadFromWebConfig("username"),
                        ApplicationService.ReadFromWebConfig("password"));
                client.EnableSsl = true;
                client.UseDefaultCredentials = false;
                client.Credentials = credentials;

                var msg = new MailMessage
                {
                    From = new MailAddress(ApplicationService.ReadFromWebConfig("username")),
                    Subject = subject,
                    IsBodyHtml = true,
                    Body = string.Format($"<!DOCTYPE html><html><head></head><body>{body}</body></html>")
                };
                msg.To.Add(new MailAddress(to));

                client.Send(msg);
            }
            catch (Exception exception)
            {
                result = false;
                new ApplicationLog.ApplicationLogManagerService().Insert(exception);
            }

            return result;
        }

        public static bool SendMailWithAttachments(string to, string subject, string serverPath, string body)
        {
            bool result = true;
            try
            {

                var client = new SmtpClient
                {
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    EnableSsl = true,
                    Host = ApplicationService.ReadFromWebConfig("Host"),
                    Port = int.Parse(ApplicationService.ReadFromWebConfig("Port"))
                };

                // setup Smtp authentication
                var credentials =
                    new System.Net.NetworkCredential(ApplicationService.ReadFromWebConfig("username"),
                        ApplicationService.ReadFromWebConfig("password"));
                client.UseDefaultCredentials = false;
                client.Credentials = credentials;

                var msg = new MailMessage
                {
                    From = new MailAddress(ApplicationService.ReadFromWebConfig("username")),
                    Subject = subject,
                    IsBodyHtml = true,
                    Body = string.Format($"<!DOCTYPE html><html><head></head><body>{body}</body></html>")
                };
                LinkedResource inline = new LinkedResource($"{serverPath}/unnamed.jpg", MediaTypeNames.Image.Jpeg);
                inline.ContentId = Guid.NewGuid().ToString();
                LinkedResource inline2 = new LinkedResource($"{serverPath}/unnamed2.jpg", MediaTypeNames.Image.Jpeg);
                inline2.ContentId = Guid.NewGuid().ToString();
                Attachment attachment = new Attachment($"{serverPath}/unnamed.jpg");
                attachment.ContentDisposition.Inline = true;

                msg.Attachments.Add(attachment);
                Attachment attachment2 = new Attachment($"{serverPath}/unnamed2.jpg");
                attachment2.ContentDisposition.Inline = true;
                msg.Attachments.Add(attachment2);
                msg.To.Add(new MailAddress(to));

                msg.Body = msg.Body.Replace("-img11-", $"cid:{attachment.ContentId}");
                msg.Body = msg.Body.Replace("-img22-", $"cid:{attachment2.ContentId}");
                /////
                client.Send(msg);
            }
            catch (Exception exception)
            {
                result = false;
                new ApplicationLog.ApplicationLogManagerService().Insert(exception);
            }

            return result;
        }

        public static string HandleOne(string mail, ViewContractViewModel contract)
        {
            mail = mail.Replace("-tenant-", contract.Tenant.Name);
            mail = mail.Replace("-name-", contract.Unit.Name);
            mail = mail.Replace("-address-", contract.Unit.Project.Address);
            mail = mail.Replace("-endDate-", contract.EndDate.ToShortDateString());
            mail = mail.Replace("-amount-", contract.ContractAmount.ToString(CultureInfo.InvariantCulture));
            mail = mail.Replace("-oneweekafterexpiration-", contract.EndDate.AddDays(7).ToShortDateString());
            return mail;
        }

        public static string HandleTwo(string mail, ViewContractViewModel contract, string evacuation, DateTime date)
        {
            mail = mail.Replace("-tenant-", contract.Tenant.Name);
            mail = mail.Replace("-number-", contract.Unit.Name);
            mail = mail.Replace("-date-", date.ToShortDateString());
            mail = mail.Replace("-evacuation-", evacuation);
            return mail;
        }

        public static string HandleThree(string mail, ViewContractViewModel contract, string announcing)
        {
            mail = mail.Replace("-tenant-", contract.Tenant.Name);
            mail = mail.Replace("-announcing-", announcing);
            return mail;
        }

        public static string HandleFour(string mail, ViewPaymentViewModel payment, string reason)
        {
            mail = mail.Replace("-tenant-", payment.Contract.Tenant.Name);
            mail = mail.Replace("-chequeno-", payment.Chqeue.ChequeNo);
            mail = mail.Replace("-bankname-", payment.Chqeue.BankName);
            mail = mail.Replace("-dd-", payment.Date.ToShortDateString());
            mail = mail.Replace("-reason-", reason);
            return mail;
        }

        public static string UnitRequestEmail(string mail, ViewRequestViewModel req)
        {
            mail = mail.Replace("-supplierName-", req.Supplier.Name);
            mail = mail.Replace("-unitName-", req.Unit.Name);
            mail = mail.Replace("-projectName-", req.Project.Name);
            mail = mail.Replace("-description-", req.Description);
            return mail;
        }

        public static string projectRequestEmail(string mail, ViewRequestViewModel req)
        {
            mail = mail.Replace("-supplierName-", req.Supplier.Name);
            mail = mail.Replace("-projectName-", req.Project.Name);
            mail = mail.Replace("-description-", req.Description);
            return mail;
        }
    }
}
