"""
Advanced AI Agent using OpenAI's GPT models for intelligent DocHub operations
"""

import json
import os
from typing import Dict, Any, List, Optional
from utils.logger import setup_logger
from clients.dochub_client import DocHubClient
from auth.jwt_handler import JWTHandler
from utils.config import Config

logger = setup_logger(__name__)

class LLMAgent:
    """Advanced AI Agent using OpenAI's GPT for intelligent DocHub operations"""
    
    def __init__(self, dochub_client: DocHubClient, jwt_handler: JWTHandler, config: Config):
        self.client = dochub_client
        self.jwt_handler = jwt_handler
        self.config = config
        
        # Initialize OpenAI client
        try:
            import openai
            self.openai_client = openai.OpenAI(api_key=os.getenv('OPENAI_API_KEY'))
            self.use_openai = True
            logger.info("OpenAI client initialized successfully")
        except Exception as e:
            logger.warning(f"OpenAI not available: {e}. Falling back to rule-based agent.")
            self.use_openai = False
        
        # Available tools with detailed descriptions
        self.tools = {
            "send_experience_letters": {
                "description": "Send experience letters to multiple employees with attachments",
                "parameters": {
                    "employees": "List of employee emails or IDs",
                    "template_id": "Document template ID",
                    "letter_type_id": "Letter type definition ID", 
                    "subject": "Email subject",
                    "content": "Email content",
                    "attachments": "List of attachment file paths",
                    "signature_id": "Signature ID (optional)"
                },
                "example": "Send experience letters to all employees in the uploaded Excel file"
            },
            "send_bulk_emails": {
                "description": "Send bulk emails using Excel data",
                "parameters": {
                    "excel_file_path": "Path to Excel file with employee data",
                    "letter_type_id": "Letter type definition ID",
                    "template_id": "Document template ID",
                    "subject": "Email subject", 
                    "content": "Email content",
                    "attachments": "List of attachment file paths",
                    "signature_id": "Signature ID (optional)"
                },
                "example": "Send bulk emails to all employees using the Excel data"
            },
            "generate_documents": {
                "description": "Generate documents from template with employee data",
                "parameters": {
                    "template_id": "Document template ID",
                    "excel_upload_id": "Excel upload ID with employee data",
                    "signature_id": "Signature ID (optional)",
                    "processing_options": "Document processing options (optional)"
                },
                "example": "Generate personalized offer letters for all employees"
            },
            "list_templates": {
                "description": "List available document templates",
                "parameters": {},
                "example": "Show me all available templates"
            },
            "get_dashboard_data": {
                "description": "Get dashboard data and statistics",
                "parameters": {},
                "example": "Show me the dashboard overview"
            },
            "get_email_history": {
                "description": "Get email history for the user",
                "parameters": {},
                "example": "Show me my email history"
            },
            "read_excel_from_system": {
                "description": "Read and analyze Excel file from user's system",
                "parameters": {
                    "file_path": "Path to Excel file",
                    "sheet_name": "Sheet name to read (optional)",
                    "max_rows": "Maximum number of rows to read (optional)"
                },
                "example": "Analyze the structure of this Excel file"
            },
            "process_excel_data": {
                "description": "Upload and process Excel file in DocHub",
                "parameters": {
                    "file_path": "Path to Excel file",
                    "letter_type_id": "Letter type definition ID"
                },
                "example": "Process this Excel file for letter generation"
            },
            "upload_file_to_dochub": {
                "description": "Upload file to DocHub system",
                "parameters": {
                    "file_path": "Path to file to upload",
                    "file_type": "Type of file (template, signature, attachment, excel)"
                },
                "example": "Upload this template to DocHub"
            },
            "get_letter_types": {
                "description": "Get available letter types/tabs",
                "parameters": {},
                "example": "Show me available letter types"
            },
            "get_signatures": {
                "description": "Get user's signature list",
                "parameters": {},
                "example": "Show me my signatures"
            }
        }
    
    async def process_message(self, message: str, token: str, file_paths: List[str]) -> str:
        """Process user message using OpenAI and execute appropriate actions"""
        
        logger.info(f"Processing message with LLM: {message}")
        logger.info(f"Available files: {file_paths}")
        
        # Check if user has uploaded files and wants to process them
        if file_paths and self._is_processing_request(message):
            return await self._process_uploaded_files(message, token, file_paths)
        
        # Check if user wants file upload guidance
        if self._should_discover_files(message, file_paths):
            return await self._process_with_file_discovery(message, token, file_paths)
        
        if self.use_openai:
            return await self._process_with_openai(message, token, file_paths)
        else:
            return await self._process_with_rules(message, token, file_paths)
    
    async def _process_with_openai(self, message: str, token: str, file_paths: List[str]) -> str:
        """Process message using OpenAI GPT"""
        
        try:
            # Create system prompt
            system_prompt = self._create_system_prompt(file_paths)
            
            # Create user message with context
            user_message = self._create_user_message(message, file_paths)
            
            # Call OpenAI API
            response = self.openai_client.chat.completions.create(
                model="gpt-4",
                messages=[
                    {"role": "system", "content": system_prompt},
                    {"role": "user", "content": user_message}
                ],
                temperature=0.1,
                max_tokens=2000
            )
            
            # Parse the response
            ai_response = response.choices[0].message.content
            logger.info(f"OpenAI response: {ai_response}")
            
            # Execute the recommended actions
            return await self._execute_ai_plan(ai_response, token, file_paths)
            
        except Exception as e:
            logger.error(f"Error with OpenAI processing: {str(e)}")
            return await self._process_with_rules(message, token, file_paths)
    
    def _create_system_prompt(self, file_paths: List[str]) -> str:
        """Create system prompt for OpenAI"""
        
        prompt = f"""You are DocHub AI Agent, an intelligent assistant for document automation and email operations.

AVAILABLE TOOLS:
{json.dumps(self.tools, indent=2)}

CURRENT CONTEXT:
- Available files: {file_paths if file_paths else 'None'}
- File types: {[f.split('.')[-1].upper() for f in file_paths] if file_paths else 'None'}

YOUR ROLE:
1. Understand the user's request
2. Analyze available files and their types
3. Determine the best sequence of actions
4. Provide a clear, step-by-step plan

RESPONSE FORMAT:
Return a JSON object with this structure:
{{
    "intent": "Brief description of what user wants",
    "actions": [
        {{
            "tool": "tool_name",
            "parameters": {{"param": "value"}},
            "reason": "Why this action is needed"
        }}
    ],
    "response": "Friendly response to user explaining what will happen"
}}

IMPORTANT RULES:
- Always check file types and suggest appropriate actions
- For Excel files, suggest reading/analyzing first
- For document generation, ensure both template and data are available
- Be specific about what each action will accomplish
- If files are missing, clearly state what's needed
- Prioritize user experience and clarity

EXAMPLES:
User: "Send experience letters to these employees" + Excel file
Response: {{
    "intent": "Send experience letters to employees",
    "actions": [
        {{"tool": "read_excel_from_system", "parameters": {{"file_path": "excel_file"}}, "reason": "Analyze employee data"}},
        {{"tool": "process_excel_data", "parameters": {{"file_path": "excel_file", "letter_type_id": "experience_letter"}}, "reason": "Process data for letters"}},
        {{"tool": "send_bulk_emails", "parameters": {{"excel_file_path": "excel_file", "letter_type_id": "experience_letter"}}, "reason": "Send letters to all employees"}}
    ],
    "response": "I'll help you send experience letters to all employees. First, I'll analyze your Excel file to understand the employee data, then process it for letter generation, and finally send the letters to everyone."
}}"""
        
        return prompt
    
    def _create_user_message(self, message: str, file_paths: List[str]) -> str:
        """Create user message with file context"""
        
        user_msg = f"User request: {message}\n\n"
        
        if file_paths:
            user_msg += "Uploaded files:\n"
            for i, file_path in enumerate(file_paths):
                file_name = file_path.split('/')[-1] if '/' in file_path else file_path
                file_type = file_path.split('.')[-1].upper() if '.' in file_path else 'UNKNOWN'
                user_msg += f"- File {i+1}: {file_name} ({file_type})\n"
        else:
            user_msg += "No files uploaded.\n"
        
        user_msg += "\nPlease provide a JSON response with the action plan."
        
        return user_msg
    
    async def _execute_ai_plan(self, ai_response: str, token: str, file_paths: List[str]) -> str:
        """Execute the AI-generated action plan"""
        
        try:
            # Parse JSON response
            plan = json.loads(ai_response)
            
            results = []
            results.append(f"🤖 **AI Agent Plan:** {plan.get('response', 'Processing your request...')}\n")
            
            # Execute each action
            for i, action in enumerate(plan.get('actions', []), 1):
                tool_name = action.get('tool')
                parameters = action.get('parameters', {})
                reason = action.get('reason', '')
                
                results.append(f"**Step {i}:** {reason}")
                
                # Map file paths to actual files
                mapped_params = self._map_file_paths(parameters, file_paths)
                mapped_params['token'] = token
                
                # Execute the tool
                try:
                    result = await self._execute_tool(tool_name, mapped_params)
                    results.append(f"✅ {result}\n")
                except Exception as e:
                    results.append(f"❌ Error: {str(e)}\n")
            
            return "\n".join(results)
            
        except json.JSONDecodeError as e:
            logger.error(f"Failed to parse AI response as JSON: {e}")
            return f"AI Response: {ai_response}\n\n(I received a response but couldn't parse it as a structured plan. The AI might need to be more specific about the JSON format.)"
        except Exception as e:
            logger.error(f"Error executing AI plan: {str(e)}")
            return f"Error executing AI plan: {str(e)}"
    
    def _map_file_paths(self, parameters: Dict[str, Any], file_paths: List[str]) -> Dict[str, Any]:
        """Map parameter file references to actual file paths"""
        
        mapped = parameters.copy()
        
        # Map common file parameter names to actual files
        for key, value in parameters.items():
            if isinstance(value, str) and value in ['excel_file', 'template_file', 'file_path']:
                if 'excel' in key.lower() or 'excel' in value:
                    # Find Excel file
                    excel_file = next((f for f in file_paths if f.lower().endswith(('.xlsx', '.xls'))), None)
                    if excel_file:
                        mapped[key] = excel_file
                elif 'template' in key.lower() or 'template' in value:
                    # Find template file
                    template_file = next((f for f in file_paths if f.lower().endswith('.docx')), None)
                    if template_file:
                        mapped[key] = template_file
                else:
                    # Use first available file
                    if file_paths:
                        mapped[key] = file_paths[0]
        
        return mapped
    
    async def _execute_tool(self, tool_name: str, parameters: Dict[str, Any]) -> str:
        """Execute a specific tool"""
        
        # Import tool modules
        from tools.email_tools import EmailTools
        from tools.document_tools import DocumentTools
        from tools.excel_tools import ExcelTools
        from tools.file_tools import FileTools
        from tools.dashboard_tools import DashboardTools
        
        # Initialize tool instances
        email_tools = EmailTools(self.client, self.config)
        document_tools = DocumentTools(self.client, self.config)
        excel_tools = ExcelTools(self.client, self.config)
        file_tools = FileTools(self.client, self.config)
        dashboard_tools = DashboardTools(self.client, self.config)
        
        # Execute the appropriate tool
        if tool_name == "send_experience_letters":
            return await email_tools.send_experience_letters(parameters)
        elif tool_name == "send_bulk_emails":
            return await email_tools.send_bulk_emails(parameters)
        elif tool_name == "generate_documents":
            return await document_tools.generate_documents(parameters)
        elif tool_name == "list_templates":
            return await document_tools.list_templates(parameters)
        elif tool_name == "get_letter_types":
            return await document_tools.get_letter_types(parameters)
        elif tool_name == "get_dashboard_data":
            return await dashboard_tools.get_dashboard_data(parameters)
        elif tool_name == "get_email_history":
            return await email_tools.get_email_history(parameters)
        elif tool_name == "read_excel_from_system":
            return await excel_tools.read_excel_from_system(parameters)
        elif tool_name == "process_excel_data":
            return await excel_tools.process_excel_data(parameters)
        elif tool_name == "upload_file_to_dochub":
            return await file_tools.upload_file_to_dochub(parameters)
        elif tool_name == "get_signatures":
            return await dashboard_tools.get_signatures(parameters)
        else:
            return f"Unknown tool: {tool_name}"
    
    async def _process_with_rules(self, message: str, token: str, file_paths: List[str]) -> str:
        """Fallback rule-based processing"""
        
        # Import the rule-based agent
        from agents.dochub_agent import DocHubAgent
        rule_agent = DocHubAgent(self.client, self.jwt_handler, self.config)
        
        return await rule_agent.process_message(message, token, file_paths)
    
    def _should_discover_files(self, message: str, file_paths: List[str]) -> bool:
        """Determine if we should discover files from local directory"""
        
        # Web browsers can't access local files, so we'll use file uploads instead
        # This method is kept for potential desktop app implementation
        return False
    
    async def _process_with_file_discovery(self, message: str, token: str, file_paths: List[str]) -> str:
        """Process message with file upload guidance (web app version)"""
        
        message_lower = message.lower()
        
        # Determine what files are needed based on the command
        needed_files = []
        
        if any(word in message_lower for word in ["send", "email", "letter", "bulk"]):
            if any(word in message_lower for word in ["employee", "staff", "personnel"]):
                needed_files.append("📊 **Employee Data File** (Excel: .xlsx, .xls)")
        
        if any(word in message_lower for word in ["template", "letter", "document", "generate"]):
            needed_files.append("📄 **Document Template** (Word: .docx, .doc)")
        
        if any(word in message_lower for word in ["payslip", "salary", "attachment", "attach"]):
            needed_files.append("📎 **Payslips/Attachments** (PDF, Word, Images: .pdf, .docx, .jpg, .png)")
        
        if any(word in message_lower for word in ["signature", "sign"]):
            needed_files.append("✍️ **Signature Image** (.jpg, .png, .pdf)")
        
        if not needed_files:
            return f"""I understand you want to: {message}

To help you with this task, please upload the relevant files using the file upload button (📎) in the chat interface.

**Common file types I can process:**
- Excel files (.xlsx, .xls) for employee data
- Word templates (.docx, .doc) for documents
- PDF files (.pdf) for payslips and documents
- Images (.jpg, .png) for signatures and scanned documents

Once you upload the files, I'll analyze their contents and create a personalized workflow for you!"""
        
        return f"""🔍 **File Upload Required**

I can help you with: "{message}"

**Please upload these files:**

{chr(10).join(needed_files)}

**How to upload:**
1. Click the 📎 (paperclip) button in the chat
2. Select your files (you can select multiple files at once)
3. I'll analyze the contents and create a personalized workflow

**What I'll do with your files:**
- 📊 **Read employee data** from Excel files
- 📄 **Process document templates** for personalization
- 📎 **Map payslips to employees** based on content analysis
- ✍️ **Apply signatures** to documents
- 📧 **Send personalized emails** with attachments

**Supported file types:**
- Excel: .xlsx, .xls (employee data)
- Word: .docx, .doc (templates)
- PDF: .pdf (payslips, documents)
- Images: .jpg, .png (signatures, scanned docs)

Upload your files and I'll take care of the rest! 🚀"""
    
    def _format_selected_files(self, selected_files: Dict[str, Dict[str, Any]]) -> str:
        """Format selected files for display"""
        
        if not selected_files:
            return "No files selected"
        
        formatted = []
        for file_type, file_info in selected_files.items():
            size_mb = file_info["size"] / (1024 * 1024)
            formatted.append(f"• **{file_type.replace('_', ' ').title()}:** {file_info['name']} ({size_mb:.1f} MB)")
        
        return "\n".join(formatted)
    
    def _format_content_analysis(self, content_analysis: Dict[str, Any]) -> str:
        """Format content analysis results for display"""
        
        if not content_analysis:
            return "No content analysis available"
        
        formatted = []
        
        # Show employee data parsing results
        if content_analysis.get("employee_data"):
            employees = content_analysis["employee_data"]
            formatted.append(f"✅ **Employee Data:** Parsed {len(employees)} employees")
            
            # Show sample employee info
            if employees:
                sample = employees[0]
                sample_info = []
                if 'email' in sample:
                    sample_info.append(f"Email: {sample['email']}")
                if 'full_name' in sample:
                    sample_info.append(f"Name: {sample['full_name']}")
                if 'employee_id' in sample:
                    sample_info.append(f"ID: {sample['employee_id']}")
                
                if sample_info:
                    formatted.append(f"   Sample: {', '.join(sample_info)}")
        
        # Show file mappings
        if content_analysis.get("file_mappings"):
            mappings = content_analysis["file_mappings"]
            mapped_count = len(mappings)
            total_files = sum(len(files) for files in mappings.values())
            formatted.append(f"✅ **File Mappings:** {mapped_count} employees have {total_files} matching files")
            
            # Show sample mappings
            sample_mappings = list(mappings.items())[:3]
            for employee_key, files in sample_mappings:
                file_names = [Path(f).name for f in files]
                formatted.append(f"   {employee_key}: {', '.join(file_names)}")
        
        # Show parsing errors
        if content_analysis.get("parsing_errors"):
            errors = content_analysis["parsing_errors"]
            formatted.append(f"⚠️ **Parsing Issues:** {len(errors)} files had parsing errors")
            for error in errors[:2]:  # Show first 2 errors
                formatted.append(f"   • {error}")
        
        return "\n".join(formatted) if formatted else "Content analysis completed successfully"
    
    def _is_processing_request(self, message: str) -> bool:
        """Check if user wants to process uploaded files"""
        
        message_lower = message.lower()
        
        processing_keywords = [
            "send", "process", "generate", "create", "use these files", 
            "with these files", "using this", "along with", "attach"
        ]
        
        return any(word in message_lower for word in processing_keywords)
    
    async def _process_uploaded_files(self, message: str, token: str, file_paths: List[str]) -> str:
        """Process uploaded files with intelligent content analysis"""
        
        try:
            from agents.content_parser import ContentParser
            content_parser = ContentParser()
            
            # Analyze uploaded files
            file_analysis = await self._analyze_uploaded_files(file_paths, content_parser)
            
            # Create intelligent mapping
            mapping_result = await self._create_file_mapping(file_analysis, content_parser)
            
            # Generate preview
            preview = await self._generate_processing_preview(message, file_analysis, mapping_result)
            
            return preview
            
        except Exception as e:
            logger.error(f"Error processing uploaded files: {str(e)}")
            return f"Error processing uploaded files: {str(e)}. Please try again."
    
    async def _analyze_uploaded_files(self, file_paths: List[str], content_parser: ContentParser) -> Dict[str, Any]:
        """Analyze all uploaded files and categorize them"""
        
        analysis = {
            "employee_data": [],
            "templates": [],
            "attachments": [],
            "signatures": [],
            "parsing_errors": []
        }
        
        for file_path in file_paths:
            try:
                file_ext = Path(file_path).suffix.lower()
                file_name = Path(file_path).name.lower()
                
                # Categorize files by type and content
                if file_ext in ['.xlsx', '.xls']:
                    # Parse Excel for employee data
                    employees = await content_parser.parse_excel_content(file_path)
                    analysis["employee_data"].extend(employees)
                    logger.info(f"Parsed {len(employees)} employees from {file_name}")
                
                elif file_ext in ['.docx', '.doc'] and any(word in file_name for word in ['template', 'letter', 'document']):
                    # Document template
                    analysis["templates"].append({
                        "path": file_path,
                        "name": Path(file_path).name,
                        "type": "template"
                    })
                
                elif file_ext in ['.jpg', '.jpeg', '.png', '.pdf'] and any(word in file_name for word in ['signature', 'sign']):
                    # Signature file
                    analysis["signatures"].append({
                        "path": file_path,
                        "name": Path(file_path).name,
                        "type": "signature"
                    })
                
                else:
                    # Potential attachment/payslip
                    content_info = await content_parser.parse_file_content(file_path)
                    analysis["attachments"].append({
                        "path": file_path,
                        "name": Path(file_path).name,
                        "type": "attachment",
                        "content_info": content_info
                    })
                
            except Exception as e:
                error_msg = f"Error analyzing {Path(file_path).name}: {str(e)}"
                analysis["parsing_errors"].append(error_msg)
                logger.error(error_msg)
        
        return analysis
    
    async def _create_file_mapping(self, file_analysis: Dict[str, Any], content_parser: ContentParser) -> Dict[str, Any]:
        """Create intelligent mapping between employees and attachments"""
        
        mapping_result = {
            "employee_count": len(file_analysis["employee_data"]),
            "file_mappings": {},
            "unmapped_files": [],
            "mapping_summary": ""
        }
        
        if not file_analysis["employee_data"]:
            mapping_result["mapping_summary"] = "No employee data found - cannot create mappings"
            return mapping_result
        
        if not file_analysis["attachments"]:
            mapping_result["mapping_summary"] = "No attachments found to map"
            return mapping_result
        
        # Map attachments to employees
        employee_data = file_analysis["employee_data"]
        attachment_files = [att["path"] for att in file_analysis["attachments"]]
        
        try:
            mappings = await content_parser.map_files_to_employees(employee_data, attachment_files)
            mapping_result["file_mappings"] = mappings
            
            # Count mapped vs unmapped
            mapped_count = len(mappings)
            total_employees = len(employee_data)
            total_files = sum(len(files) for files in mappings.values())
            
            mapping_result["mapping_summary"] = f"Successfully mapped {mapped_count}/{total_employees} employees to {total_files} files"
            
        except Exception as e:
            mapping_result["mapping_summary"] = f"Error creating mappings: {str(e)}"
            logger.error(f"Error creating file mappings: {str(e)}")
        
        return mapping_result
    
    async def _generate_processing_preview(self, message: str, file_analysis: Dict[str, Any], mapping_result: Dict[str, Any]) -> str:
        """Generate a comprehensive preview of what will be processed"""
        
        preview_parts = []
        preview_parts.append("🔍 **File Analysis Complete**\n")
        
        # Show uploaded files summary
        preview_parts.append("**Files Uploaded:**")
        if file_analysis["employee_data"]:
            preview_parts.append(f"📊 **Employee Data:** {len(file_analysis['employee_data'])} employees parsed")
        if file_analysis["templates"]:
            template_names = [t["name"] for t in file_analysis["templates"]]
            preview_parts.append(f"📄 **Templates:** {', '.join(template_names)}")
        if file_analysis["attachments"]:
            preview_parts.append(f"📎 **Attachments:** {len(file_analysis['attachments'])} files")
        if file_analysis["signatures"]:
            signature_names = [s["name"] for s in file_analysis["signatures"]]
            preview_parts.append(f"✍️ **Signatures:** {', '.join(signature_names)}")
        
        preview_parts.append("")
        
        # Show content analysis
        preview_parts.append("**Content Analysis:**")
        if file_analysis["employee_data"]:
            sample_emp = file_analysis["employee_data"][0]
            sample_info = []
            if 'email' in sample_emp:
                sample_info.append(f"Email: {sample_emp['email']}")
            if 'full_name' in sample_emp:
                sample_info.append(f"Name: {sample_emp['full_name']}")
            if 'employee_id' in sample_emp:
                sample_info.append(f"ID: {sample_emp['employee_id']}")
            
            preview_parts.append(f"✅ **Employee Data:** Parsed {len(file_analysis['employee_data'])} employees")
            if sample_info:
                preview_parts.append(f"   Sample: {', '.join(sample_info)}")
        
        # Show file mappings
        if mapping_result["file_mappings"]:
            mappings = mapping_result["file_mappings"]
            preview_parts.append(f"✅ **File Mappings:** {mapping_result['mapping_summary']}")
            
            # Show sample mappings
            sample_mappings = list(mappings.items())[:3]
            for employee_key, files in sample_mappings:
                file_names = [Path(f).name for f in files]
                preview_parts.append(f"   {employee_key}: {', '.join(file_names[:2])}{'...' if len(file_names) > 2 else ''}")
        else:
            preview_parts.append(f"⚠️ **File Mappings:** {mapping_result['mapping_summary']}")
        
        # Show parsing errors
        if file_analysis["parsing_errors"]:
            preview_parts.append(f"⚠️ **Parsing Issues:** {len(file_analysis['parsing_errors'])} files had issues")
            for error in file_analysis["parsing_errors"][:2]:
                preview_parts.append(f"   • {error}")
        
        preview_parts.append("")
        
        # Show action preview
        action_summary = self._create_action_summary_from_analysis(message, file_analysis, mapping_result)
        preview_parts.append(f"**Action Preview:**")
        preview_parts.append(action_summary)
        
        preview_parts.append("")
        preview_parts.append("**⚠️ Confirmation Required:**")
        preview_parts.append("This action will process the files and send emails. Do you want to proceed?")
        preview_parts.append("")
        preview_parts.append("**To confirm, reply with:** \"Yes, proceed\" or \"Confirm\"")
        preview_parts.append("**To cancel, reply with:** \"No\" or \"Cancel\"")
        
        return "\n".join(preview_parts)
    
    def _create_action_summary_from_analysis(self, message: str, file_analysis: Dict[str, Any], mapping_result: Dict[str, Any]) -> str:
        """Create action summary based on file analysis"""
        
        employee_count = len(file_analysis["employee_data"])
        template_count = len(file_analysis["templates"])
        attachment_count = len(file_analysis["attachments"])
        mapped_count = len(mapping_result["file_mappings"])
        
        if employee_count > 0 and template_count > 0:
            if attachment_count > 0:
                return f"Generate {template_count} type(s) of documents for {employee_count} employees with {attachment_count} attachments ({mapped_count} employees have mapped files) and send via email"
            else:
                return f"Generate {template_count} type(s) of documents for {employee_count} employees and send via email"
        elif employee_count > 0:
            return f"Process {employee_count} employees and send emails"
        elif template_count > 0:
            return f"Upload and manage {template_count} template(s)"
        else:
            return f"Process uploaded files based on: {message}"
