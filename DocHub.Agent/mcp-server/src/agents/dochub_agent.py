"""
DocHub AI Agent - Processes natural language and calls appropriate tools
"""

import json
import re
from typing import Dict, Any, List, Optional
from utils.logger import setup_logger
from clients.dochub_client import DocHubClient
from auth.jwt_handler import JWTHandler
from utils.config import Config

logger = setup_logger(__name__)

class DocHubAgent:
    """AI Agent that processes natural language and executes DocHub operations"""
    
    def __init__(self, dochub_client: DocHubClient, jwt_handler: JWTHandler, config: Config):
        self.client = dochub_client
        self.jwt_handler = jwt_handler
        self.config = config
        
        # Available tools and their descriptions
        self.tools = {
            "send_experience_letters": {
                "description": "Send experience letters to multiple employees with attachments",
                "keywords": ["send", "experience", "letter", "employee", "email"],
                "requires_files": ["excel", "template"]
            },
            "send_bulk_emails": {
                "description": "Send bulk emails using Excel data",
                "keywords": ["send", "bulk", "email", "mass", "multiple"],
                "requires_files": ["excel"]
            },
            "generate_documents": {
                "description": "Generate documents from template with employee data",
                "keywords": ["generate", "create", "document", "letter", "template"],
                "requires_files": ["excel", "template"]
            },
            "list_templates": {
                "description": "List available document templates",
                "keywords": ["list", "show", "template", "available"],
                "requires_files": []
            },
            "get_dashboard_data": {
                "description": "Get dashboard data and statistics",
                "keywords": ["dashboard", "statistics", "analytics", "data", "overview"],
                "requires_files": []
            },
            "get_email_history": {
                "description": "Get email history for the user",
                "keywords": ["email", "history", "sent", "previous", "list"],
                "requires_files": []
            },
            "read_excel_from_system": {
                "description": "Read and analyze Excel file from user's system",
                "keywords": ["read", "analyze", "excel", "file", "data"],
                "requires_files": ["excel"]
            },
            "upload_file_to_dochub": {
                "description": "Upload file to DocHub system",
                "keywords": ["upload", "file", "dochub"],
                "requires_files": ["any"]
            }
        }
    
    async def process_message(self, message: str, token: str, file_paths: List[str]) -> str:
        """Process user message and execute appropriate actions"""
        
        logger.info(f"Processing message: {message}")
        logger.info(f"Available files: {file_paths}")
        
        # Extract intent and parameters
        intent = self._extract_intent(message)
        logger.info(f"Extracted intent: {intent}")
        
        # Execute the appropriate action
        try:
            if intent["action"] == "send_experience_letters":
                return await self._handle_send_experience_letters(message, token, file_paths)
            elif intent["action"] == "send_bulk_emails":
                return await self._handle_send_bulk_emails(message, token, file_paths)
            elif intent["action"] == "generate_documents":
                return await self._handle_generate_documents(message, token, file_paths)
            elif intent["action"] == "list_templates":
                return await self._handle_list_templates(token)
            elif intent["action"] == "get_dashboard_data":
                return await self._handle_get_dashboard_data(token)
            elif intent["action"] == "get_email_history":
                return await self._handle_get_email_history(token)
            elif intent["action"] == "read_excel":
                return await self._handle_read_excel(file_paths)
            elif intent["action"] == "upload_file":
                return await self._handle_upload_file(message, token, file_paths)
            elif intent["action"] == "help":
                return self._get_help_message()
            else:
                return await self._handle_unknown_request(message, file_paths)
                
        except Exception as e:
            logger.error(f"Error executing action {intent['action']}: {str(e)}")
            return f"I encountered an error while processing your request: {str(e)}\n\nPlease try again or contact support if the issue persists."
    
    def _extract_intent(self, message: str) -> Dict[str, Any]:
        """Extract user intent from natural language message"""
        
        message_lower = message.lower()
        
        # Check for specific patterns
        if any(word in message_lower for word in ["send", "email", "letter"]) and any(word in message_lower for word in ["experience", "employee", "bulk"]):
            if "bulk" in message_lower or "multiple" in message_lower:
                return {"action": "send_bulk_emails", "confidence": 0.9}
            else:
                return {"action": "send_experience_letters", "confidence": 0.8}
        
        elif any(word in message_lower for word in ["generate", "create", "make"]) and any(word in message_lower for word in ["document", "letter", "template"]):
            return {"action": "generate_documents", "confidence": 0.9}
        
        elif any(word in message_lower for word in ["list", "show", "get"]) and any(word in message_lower for word in ["template", "templates"]):
            return {"action": "list_templates", "confidence": 0.9}
        
        elif any(word in message_lower for word in ["dashboard", "analytics", "statistics", "overview"]):
            return {"action": "get_dashboard_data", "confidence": 0.9}
        
        elif any(word in message_lower for word in ["email", "history", "sent", "previous"]):
            return {"action": "get_email_history", "confidence": 0.8}
        
        elif any(word in message_lower for word in ["read", "analyze", "excel", "file"]):
            return {"action": "read_excel", "confidence": 0.8}
        
        elif any(word in message_lower for word in ["upload", "file"]):
            return {"action": "upload_file", "confidence": 0.8}
        
        elif any(word in message_lower for word in ["help", "what can you do", "capabilities"]):
            return {"action": "help", "confidence": 1.0}
        
        else:
            return {"action": "unknown", "confidence": 0.0}
    
    async def _handle_send_experience_letters(self, message: str, token: str, file_paths: List[str]) -> str:
        """Handle sending experience letters"""
        
        # Check for required files
        excel_file = None
        template_file = None
        
        for file_path in file_paths:
            if file_path.lower().endswith(('.xlsx', '.xls')):
                excel_file = file_path
            elif file_path.lower().endswith('.docx'):
                template_file = file_path
        
        if not excel_file:
            return "To send experience letters, please upload an Excel file with employee data."
        
        try:
            # First, read and analyze the Excel file
            from tools.excel_tools import ExcelTools
            excel_tools = ExcelTools(self.client, self.config)
            
            excel_analysis = await excel_tools.read_excel_from_system({
                "file_path": excel_file,
                "max_rows": 10
            })
            
            # Process the Excel data
            process_result = await excel_tools.process_excel_data({
                "token": token,
                "file_path": excel_file,
                "letter_type_id": "experience_letter"  # Default letter type
            })
            
            # If template is provided, upload it
            if template_file:
                from tools.document_tools import DocumentTools
                doc_tools = DocumentTools(self.client, self.config)
                
                template_result = await doc_tools.upload_template({
                    "token": token,
                    "template_path": template_file,
                    "name": "Experience Letter Template"
                })
            
            return f"""📧 **Experience Letters Processing Started**

✅ **Excel Analysis:**
{excel_analysis}

✅ **Processing Result:**
{process_result}

{'✅ **Template Uploaded:** ' + template_result if template_file else 'ℹ️ **Note:** Using default template'}

The system is now processing your experience letters. You'll receive notifications as the emails are sent."""
            
        except Exception as e:
            return f"Error processing experience letters: {str(e)}"
    
    async def _handle_send_bulk_emails(self, message: str, token: str, file_paths: List[str]) -> str:
        """Handle sending bulk emails"""
        
        excel_file = None
        for file_path in file_paths:
            if file_path.lower().endswith(('.xlsx', '.xls')):
                excel_file = file_path
                break
        
        if not excel_file:
            return "To send bulk emails, please upload an Excel file with employee data."
        
        try:
            from tools.excel_tools import ExcelTools
            excel_tools = ExcelTools(self.client, self.config)
            
            # Analyze Excel structure
            analysis = await excel_tools.analyze_excel_structure({
                "file_path": excel_file
            })
            
            # Process Excel data
            result = await excel_tools.process_excel_data({
                "token": token,
                "file_path": excel_file,
                "letter_type_id": "bulk_email"
            })
            
            return f"""📧 **Bulk Email Processing Started**

✅ **Excel Structure Analysis:**
{analysis}

✅ **Processing Result:**
{result}

The system is now processing your bulk email request."""
            
        except Exception as e:
            return f"Error processing bulk emails: {str(e)}"
    
    async def _handle_generate_documents(self, message: str, token: str, file_paths: List[str]) -> str:
        """Handle document generation"""
        
        excel_file = None
        template_file = None
        
        for file_path in file_paths:
            if file_path.lower().endswith(('.xlsx', '.xls')):
                excel_file = file_path
            elif file_path.lower().endswith('.docx'):
                template_file = file_path
        
        if not excel_file:
            return "To generate documents, please upload an Excel file with employee data."
        
        if not template_file:
            return "To generate documents, please upload both an Excel file with employee data and a Word template (.docx file)."
        
        try:
            from tools.document_tools import DocumentTools
            doc_tools = DocumentTools(self.client, self.config)
            
            # Upload template
            template_result = await doc_tools.upload_template({
                "token": token,
                "template_path": template_file,
                "name": "Document Template"
            })
            
            return f"""📄 **Document Generation Started**

✅ **Template Uploaded:**
{template_result}

✅ **Excel File Ready:**
{excel_file}

The system will now generate personalized documents for each employee in your Excel file."""
            
        except Exception as e:
            return f"Error generating documents: {str(e)}"
    
    async def _handle_list_templates(self, token: str) -> str:
        """Handle listing templates"""
        
        try:
            from tools.document_tools import DocumentTools
            doc_tools = DocumentTools(self.client, self.config)
            
            result = await doc_tools.list_templates({"token": token})
            return f"📋 **Available Templates:**\n\n{result}"
            
        except Exception as e:
            return f"Error listing templates: {str(e)}"
    
    async def _handle_get_dashboard_data(self, token: str) -> str:
        """Handle getting dashboard data"""
        
        try:
            from tools.dashboard_tools import DashboardTools
            dashboard_tools = DashboardTools(self.client, self.config)
            
            result = await dashboard_tools.get_dashboard_data({"token": token})
            return f"📊 **Dashboard Data:**\n\n{result}"
            
        except Exception as e:
            return f"Error getting dashboard data: {str(e)}"
    
    async def _handle_get_email_history(self, token: str) -> str:
        """Handle getting email history"""
        
        try:
            from tools.email_tools import EmailTools
            email_tools = EmailTools(self.client, self.config)
            
            result = await email_tools.get_email_history({"token": token})
            return f"📧 **Email History:**\n\n{result}"
            
        except Exception as e:
            return f"Error getting email history: {str(e)}"
    
    async def _handle_read_excel(self, file_paths: List[str]) -> str:
        """Handle reading Excel files"""
        
        excel_file = None
        for file_path in file_paths:
            if file_path.lower().endswith(('.xlsx', '.xls')):
                excel_file = file_path
                break
        
        if not excel_file:
            return "Please upload an Excel file (.xlsx or .xls) to analyze."
        
        try:
            from tools.excel_tools import ExcelTools
            excel_tools = ExcelTools(self.client, self.config)
            
            result = await excel_tools.read_excel_from_system({
                "file_path": excel_file,
                "max_rows": 20
            })
            
            return f"📊 **Excel File Analysis:**\n\n{result}"
            
        except Exception as e:
            return f"Error reading Excel file: {str(e)}"
    
    async def _handle_upload_file(self, message: str, token: str, file_paths: List[str]) -> str:
        """Handle file uploads"""
        
        if not file_paths:
            return "Please select files to upload."
        
        try:
            from tools.file_tools import FileTools
            file_tools = FileTools(self.client, self.config)
            
            results = []
            for file_path in file_paths:
                result = await file_tools.upload_file_to_dochub({
                    "token": token,
                    "file_path": file_path,
                    "file_type": "attachment"
                })
                results.append(result)
            
            return f"📁 **Files Uploaded Successfully:**\n\n" + "\n".join(results)
            
        except Exception as e:
            return f"Error uploading files: {str(e)}"
    
    def _get_help_message(self) -> str:
        """Get help message"""
        
        return """🤖 **DocHub AI Agent - What I Can Do**

I'm your intelligent assistant for DocHub operations. Here's what I can help you with:

📧 **Email Operations:**
• "Send experience letters to these employees" (upload Excel + template)
• "Send bulk emails to all employees" (upload Excel file)
• "Show me my email history"
• "Check email status for job 123"

📄 **Document Generation:**
• "Generate offer letters for new hires" (upload Excel + template)
• "Create contracts for these employees" (upload Excel + template)
• "List all available templates"
• "Upload a new template"

📊 **Excel Processing:**
• "Analyze this Excel file" (upload Excel file)
• "Read employee data from Excel" (upload Excel file)
• "Process Excel data for letters" (upload Excel file)

📁 **File Management:**
• "Upload these files to DocHub" (select files)
• "List my files in DocHub"
• "Download file with ID 123"

📈 **Dashboard & Analytics:**
• "Show me the dashboard"
• "Get analytics data"
• "What's my system overview?"

**How to Use:**
1. Upload relevant files (Excel, Word templates, etc.)
2. Tell me what you want to do in natural language
3. I'll process your request and execute the appropriate actions

**Example Commands:**
• "Send experience letters to these 50 employees" + upload employees.xlsx
• "Generate offer letters for new hires" + upload template.docx + new_hires.xlsx
• "Show me the dashboard analytics"

Just tell me what you need, and I'll handle the rest! 🚀"""
    
    async def _handle_unknown_request(self, message: str, file_paths: List[str]) -> str:
        """Handle unknown requests"""
        
        response = f"I understand you want to: {message}\n\n"
        
        if file_paths:
            response += f"I see you've uploaded {len(file_paths)} file(s). "
            file_types = [f.split('.')[-1].upper() for f in file_paths]
            response += f"File types: {', '.join(file_types)}\n\n"
        
        response += """I can help you with:

📧 **Email Operations** - Send letters, bulk emails, check status
📄 **Document Generation** - Create personalized documents from templates  
📊 **Excel Processing** - Analyze and process employee data
📁 **File Management** - Upload, download, and manage files
📈 **Dashboard & Analytics** - View statistics and system data

Could you be more specific about what you'd like to do? For example:
• "Send experience letters to these employees"
• "Generate offer letters for new hires" 
• "Show me the dashboard"
• "Analyze this Excel file"

Or type 'help' for a complete list of capabilities."""
        
        return response

