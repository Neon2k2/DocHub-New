"""
Email tools for DocHub MCP Server
"""

import json
from typing import Dict, Any, List
from mcp.types import Tool, TextContent
from clients.dochub_client import DocHubClient
from utils.config import Config
from utils.logger import setup_logger

logger = setup_logger(__name__)

class EmailTools:
    """MCP tools for email operations"""
    
    def __init__(self, dochub_client: DocHubClient, config: Config):
        self.client = dochub_client
        self.config = config
    
    def get_tools(self) -> Dict[str, Tool]:
        """Get all email tools"""
        return {
            "send_experience_letters": Tool(
                name="send_experience_letters",
                description="Send experience letters to multiple employees with attachments",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "employees": {"type": "array", "items": {"type": "string"}, "description": "List of employee emails or IDs"},
                        "template_id": {"type": "string", "description": "Document template ID"},
                        "letter_type_id": {"type": "string", "description": "Letter type definition ID"},
                        "subject": {"type": "string", "description": "Email subject"},
                        "content": {"type": "string", "description": "Email content"},
                        "attachments": {"type": "array", "items": {"type": "string"}, "description": "List of attachment file paths"},
                        "signature_id": {"type": "string", "description": "Signature ID (optional)"}
                    },
                    "required": ["token", "employees", "template_id", "letter_type_id", "subject", "content"]
                }
            ),
            "send_bulk_emails": Tool(
                name="send_bulk_emails",
                description="Send bulk emails using Excel data",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "excel_file_path": {"type": "string", "description": "Path to Excel file with employee data"},
                        "letter_type_id": {"type": "string", "description": "Letter type definition ID"},
                        "template_id": {"type": "string", "description": "Document template ID"},
                        "subject": {"type": "string", "description": "Email subject"},
                        "content": {"type": "string", "description": "Email content"},
                        "attachments": {"type": "array", "items": {"type": "string"}, "description": "List of attachment file paths"},
                        "signature_id": {"type": "string", "description": "Signature ID (optional)"}
                    },
                    "required": ["token", "excel_file_path", "letter_type_id", "template_id", "subject", "content"]
                }
            ),
            "get_email_status": Tool(
                name="get_email_status",
                description="Get status of email job",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "job_id": {"type": "string", "description": "Email job ID"}
                    },
                    "required": ["token", "job_id"]
                }
            ),
            "get_email_history": Tool(
                name="get_email_history",
                description="Get email history for the user",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"}
                    },
                    "required": ["token"]
                }
            )
        }
    
    async def send_experience_letters(self, args: Dict[str, Any]) -> str:
        """Send experience letters to multiple employees"""
        try:
            token = args["token"]
            employees = args["employees"]
            template_id = args["template_id"]
            letter_type_id = args["letter_type_id"]
            subject = args["subject"]
            content = args["content"]
            attachments = args.get("attachments", [])
            signature_id = args.get("signature_id")
            
            # Upload attachments if provided
            attachment_ids = []
            for attachment_path in attachments:
                try:
                    upload_result = await self.client.upload_file(token, attachment_path, "attachment")
                    attachment_ids.append(upload_result.get("id"))
                    logger.info(f"Uploaded attachment: {attachment_path}")
                except Exception as e:
                    logger.error(f"Failed to upload attachment {attachment_path}: {str(e)}")
                    return f"Error uploading attachment {attachment_path}: {str(e)}"
            
            # Prepare email data
            email_data = {
                "letterTypeDefinitionId": letter_type_id,
                "templateId": template_id,
                "subject": subject,
                "content": content,
                "attachments": json.dumps(attachment_ids) if attachment_ids else None,
                "signatureId": signature_id,
                "recipients": employees
            }
            
            # Send emails
            result = await self.client.send_email(token, email_data)
            
            return f"Successfully sent experience letters to {len(employees)} employees. Job ID: {result.get('id', 'unknown')}"
            
        except Exception as e:
            logger.error(f"Error sending experience letters: {str(e)}")
            return f"Error sending experience letters: {str(e)}"
    
    async def send_bulk_emails(self, args: Dict[str, Any]) -> str:
        """Send bulk emails using Excel data"""
        try:
            token = args["token"]
            excel_file_path = args["excel_file_path"]
            letter_type_id = args["letter_type_id"]
            template_id = args["template_id"]
            subject = args["subject"]
            content = args["content"]
            attachments = args.get("attachments", [])
            signature_id = args.get("signature_id")
            
            # Upload Excel file
            excel_result = await self.client.upload_excel(token, excel_file_path)
            excel_id = excel_result.get("id")
            
            if not excel_id:
                return "Error: Failed to upload Excel file"
            
            # Process Excel data
            process_result = await self.client.process_excel(token, excel_id, letter_type_id)
            
            # Upload attachments if provided
            attachment_ids = []
            for attachment_path in attachments:
                try:
                    upload_result = await self.client.upload_file(token, attachment_path, "attachment")
                    attachment_ids.append(upload_result.get("id"))
                    logger.info(f"Uploaded attachment: {attachment_path}")
                except Exception as e:
                    logger.error(f"Failed to upload attachment {attachment_path}: {str(e)}")
                    return f"Error uploading attachment {attachment_path}: {str(e)}"
            
            # Prepare bulk email data
            bulk_data = {
                "letterTypeDefinitionId": letter_type_id,
                "templateId": template_id,
                "excelUploadIds": [excel_id],
                "subject": subject,
                "content": content,
                "attachments": json.dumps(attachment_ids) if attachment_ids else None,
                "signatureId": signature_id
            }
            
            # Send bulk emails
            result = await self.client.send_bulk_emails(token, bulk_data)
            
            return f"Successfully initiated bulk email sending. Excel ID: {excel_id}, Jobs created: {len(result) if isinstance(result, list) else 1}"
            
        except Exception as e:
            logger.error(f"Error sending bulk emails: {str(e)}")
            return f"Error sending bulk emails: {str(e)}"
    
    async def get_email_status(self, args: Dict[str, Any]) -> str:
        """Get email job status"""
        try:
            token = args["token"]
            job_id = args["job_id"]
            
            result = await self.client.get_email_status(token, job_id)
            
            status = result.get("status", "unknown")
            sent_at = result.get("sentAt")
            error = result.get("error")
            
            response = f"Email Job {job_id} Status: {status}"
            if sent_at:
                response += f"\nSent at: {sent_at}"
            if error:
                response += f"\nError: {error}"
            
            return response
            
        except Exception as e:
            logger.error(f"Error getting email status: {str(e)}")
            return f"Error getting email status: {str(e)}"
    
    async def get_email_history(self, args: Dict[str, Any]) -> str:
        """Get email history"""
        try:
            token = args["token"]
            
            result = await self.client.get_email_history(token)
            
            if isinstance(result, list):
                history_summary = f"Found {len(result)} email jobs:\n"
                for job in result[:10]:  # Show first 10
                    history_summary += f"- Job {job.get('id', 'unknown')}: {job.get('status', 'unknown')} - {job.get('subject', 'No subject')}\n"
                if len(result) > 10:
                    history_summary += f"... and {len(result) - 10} more jobs"
                return history_summary
            else:
                return f"Email history: {result}"
            
        except Exception as e:
            logger.error(f"Error getting email history: {str(e)}")
            return f"Error getting email history: {str(e)}"

