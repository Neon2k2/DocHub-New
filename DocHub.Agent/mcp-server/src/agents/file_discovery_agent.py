"""
File Discovery Agent - Automatically finds and fetches files from user's local directory
"""

import os
import glob
import re
from pathlib import Path
from typing import Dict, Any, List, Optional, Tuple
from utils.logger import setup_logger
from clients.dochub_client import DocHubClient
from auth.jwt_handler import JWTHandler
from utils.config import Config
from agents.content_parser import ContentParser

logger = setup_logger(__name__)

class FileDiscoveryAgent:
    """Agent that discovers and fetches files from user's local directory based on commands"""
    
    def __init__(self, dochub_client: DocHubClient, jwt_handler: JWTHandler, config: Config):
        self.client = dochub_client
        self.jwt_handler = jwt_handler
        self.config = config
        self.content_parser = ContentParser()
        
        # Common file patterns and their purposes
        self.file_patterns = {
            "employee_data": {
                "patterns": ["*employee*", "*staff*", "*personnel*", "*roster*", "*directory*"],
                "extensions": [".xlsx", ".xls", ".csv"],
                "description": "Employee data files"
            },
            "templates": {
                "patterns": ["*template*", "*letter*", "*document*", "*contract*", "*offer*", "*experience*"],
                "extensions": [".docx", ".doc"],
                "description": "Document templates"
            },
            "signatures": {
                "patterns": ["*signature*", "*sign*"],
                "extensions": [".jpg", ".jpeg", ".png", ".pdf"],
                "description": "Signature images"
            },
            "attachments": {
                "patterns": ["*attachment*", "*attachment*", "*document*", "*file*"],
                "extensions": [".pdf", ".docx", ".doc", ".jpg", ".jpeg", ".png"],
                "description": "Additional attachments"
            }
        }
        
        # Common directory patterns to search
        self.search_directories = [
            "~/Documents",
            "~/Desktop", 
            "~/Downloads",
            "~/Documents/Work",
            "~/Documents/HR",
            "~/Documents/Employees",
            "~/Documents/Templates",
            "./uploads",
            "./documents"
        ]
    
    async def discover_files_for_command(self, command: str, user_home_dir: str = None) -> Dict[str, Any]:
        """Discover relevant files based on user command"""
        
        logger.info(f"Discovering files for command: {command}")
        
        # Expand user home directory
        if user_home_dir:
            home_dir = Path(user_home_dir).expanduser()
        else:
            home_dir = Path.home()
        
        # Analyze command to determine what files are needed
        file_requirements = self._analyze_command_requirements(command)
        logger.info(f"File requirements: {file_requirements}")
        
        # Search for files
        discovered_files = {}
        for file_type, requirements in file_requirements.items():
            files = await self._search_for_files(file_type, requirements, home_dir)
            if files:
                discovered_files[file_type] = files
        
        # Parse file contents and create intelligent mapping
        content_analysis = await self._analyze_file_contents(discovered_files)
        
        return {
            "command": command,
            "requirements": file_requirements,
            "discovered_files": discovered_files,
            "content_analysis": content_analysis,
            "search_summary": self._create_search_summary(discovered_files)
        }
    
    def _analyze_command_requirements(self, command: str) -> Dict[str, Dict[str, Any]]:
        """Analyze command to determine what files are needed"""
        
        command_lower = command.lower()
        requirements = {}
        
        # Check for employee data needs
        if any(word in command_lower for word in ["employee", "staff", "personnel", "send", "bulk", "experience", "offer"]):
            requirements["employee_data"] = {
                "required": True,
                "patterns": ["*employee*", "*staff*", "*personnel*", "*roster*", "*directory*"],
                "extensions": [".xlsx", ".xls", ".csv"],
                "description": "Employee data for sending letters/emails"
            }
        
        # Check for template needs
        if any(word in command_lower for word in ["template", "letter", "document", "contract", "offer", "experience", "generate"]):
            requirements["templates"] = {
                "required": True,
                "patterns": ["*template*", "*letter*", "*document*", "*contract*", "*offer*", "*experience*"],
                "extensions": [".docx", ".doc"],
                "description": "Document templates for generation"
            }
        
        # Check for signature needs
        if any(word in command_lower for word in ["signature", "sign", "signed"]):
            requirements["signatures"] = {
                "required": False,
                "patterns": ["*signature*", "*sign*"],
                "extensions": [".jpg", ".jpeg", ".png", ".pdf"],
                "description": "Signature images for documents"
            }
        
        # Check for attachment needs
        if any(word in command_lower for word in ["attachment", "attach", "include", "with"]):
            requirements["attachments"] = {
                "required": False,
                "patterns": ["*attachment*", "*document*", "*file*"],
                "extensions": [".pdf", ".docx", ".doc", ".jpg", ".jpeg", ".png"],
                "description": "Additional attachments"
            }
        
        return requirements
    
    async def _search_for_files(self, file_type: str, requirements: Dict[str, Any], home_dir: Path) -> List[Dict[str, Any]]:
        """Search for files matching the requirements"""
        
        found_files = []
        patterns = requirements.get("patterns", [])
        extensions = requirements.get("extensions", [])
        
        # Search in common directories
        for search_dir in self.search_directories:
            search_path = Path(search_dir).expanduser()
            
            if not search_path.exists():
                continue
            
            # Search with patterns
            for pattern in patterns:
                for ext in extensions:
                    search_pattern = f"{pattern}{ext}"
                    matches = list(search_path.glob(search_pattern))
                    
                    for match in matches:
                        if match.is_file():
                            file_info = {
                                "path": str(match),
                                "name": match.name,
                                "size": match.stat().st_size,
                                "modified": match.stat().st_mtime,
                                "type": file_type,
                                "description": requirements.get("description", "")
                            }
                            found_files.append(file_info)
            
            # Also search recursively in subdirectories
            for ext in extensions:
                recursive_pattern = f"**/*{ext}"
                matches = list(search_path.glob(recursive_pattern))
                
                for match in matches:
                    if match.is_file():
                        # Check if filename matches any pattern
                        filename_lower = match.name.lower()
                        if any(pattern.replace("*", "").lower() in filename_lower for pattern in patterns):
                            file_info = {
                                "path": str(match),
                                "name": match.name,
                                "size": match.stat().st_size,
                                "modified": match.stat().st_mtime,
                                "type": file_type,
                                "description": requirements.get("description", "")
                            }
                            found_files.append(file_info)
        
        # Remove duplicates and sort by modification time (newest first)
        unique_files = {}
        for file_info in found_files:
            if file_info["path"] not in unique_files:
                unique_files[file_info["path"]] = file_info
        
        sorted_files = sorted(unique_files.values(), key=lambda x: x["modified"], reverse=True)
        
        # Limit results to top 5 per type
        return sorted_files[:5]
    
    def _create_search_summary(self, discovered_files: Dict[str, List[Dict[str, Any]]]) -> str:
        """Create a summary of discovered files"""
        
        if not discovered_files:
            return "No relevant files found in common directories."
        
        summary_parts = []
        for file_type, files in discovered_files.items():
            if files:
                summary_parts.append(f"**{file_type.replace('_', ' ').title()}:** {len(files)} files found")
                for file_info in files[:3]:  # Show top 3
                    size_mb = file_info["size"] / (1024 * 1024)
                    summary_parts.append(f"  • {file_info['name']} ({size_mb:.1f} MB)")
                if len(files) > 3:
                    summary_parts.append(f"  • ... and {len(files) - 3} more")
        
        return "\n".join(summary_parts)
    
    async def create_preview_and_confirmation(self, command: str, discovered_files: Dict[str, List[Dict[str, Any]]], user_info: Dict[str, Any], content_analysis: Dict[str, Any] = None) -> Dict[str, Any]:
        """Create a preview of what will be sent and to whom"""
        
        preview = {
            "command": command,
            "action_summary": self._create_action_summary(command, discovered_files),
            "files_to_use": self._select_best_files(discovered_files),
            "recipients_preview": await self._get_recipients_preview(discovered_files, content_analysis),
            "content_analysis": content_analysis,
            "confirmation_required": True
        }
        
        return preview
    
    def _create_action_summary(self, command: str, discovered_files: Dict[str, List[Dict[str, Any]]]) -> str:
        """Create a summary of what action will be performed"""
        
        if "employee_data" in discovered_files and "templates" in discovered_files:
            employee_count = len(discovered_files["employee_data"])
            template_count = len(discovered_files["templates"])
            return f"Generate {template_count} type(s) of documents for {employee_count} employee(s) and send via email"
        elif "employee_data" in discovered_files:
            return f"Process employee data and send emails to {len(discovered_files['employee_data'])} employee(s)"
        elif "templates" in discovered_files:
            return f"Upload and manage {len(discovered_files['templates'])} template(s)"
        else:
            return f"Execute command: {command}"
    
    def _select_best_files(self, discovered_files: Dict[str, List[Dict[str, Any]]]) -> Dict[str, Dict[str, Any]]:
        """Select the best files for each type"""
        
        selected = {}
        
        for file_type, files in discovered_files.items():
            if files:
                # Select the most recent file
                best_file = max(files, key=lambda x: x["modified"])
                selected[file_type] = best_file
        
        return selected
    
    async def _get_recipients_preview(self, discovered_files: Dict[str, List[Dict[str, Any]]], content_analysis: Dict[str, Any] = None) -> str:
        """Get a preview of who will receive the emails"""
        
        if content_analysis and content_analysis.get("employee_data"):
            employees = content_analysis["employee_data"]
            employee_count = len(employees)
            
            # Get sample emails
            sample_emails = []
            for emp in employees[:5]:  # First 5 employees
                if 'email' in emp and emp['email']:
                    sample_emails.append(emp['email'])
                elif 'full_name' in emp and emp['full_name']:
                    sample_emails.append(f"{emp['full_name']} (no email)")
            
            preview = f"**Recipients:** {employee_count} employees"
            if sample_emails:
                preview += f"\n**Sample recipients:** {', '.join(sample_emails[:3])}"
                if len(sample_emails) > 3:
                    preview += f" (and {len(sample_emails) - 3} more)"
            
            # Show file mappings if available
            if content_analysis.get("file_mappings"):
                mapped_count = len([emp for emp in employees if self.content_parser._get_employee_key(emp) in content_analysis["file_mappings"]])
                preview += f"\n**Files mapped:** {mapped_count}/{employee_count} employees have matching files"
            
            return preview
        
        # Fallback to old method
        if "employee_data" not in discovered_files:
            return "No employee data found - cannot determine recipients"
        
        # Try to read the first few rows of the employee data file
        try:
            employee_file = discovered_files["employee_data"][0]
            file_path = employee_file["path"]
            
            # Read Excel file to get employee count and sample data
            import openpyxl
            workbook = openpyxl.load_workbook(file_path, read_only=True)
            worksheet = workbook.active
            
            employee_count = 0
            sample_emails = []
            
            for row_num, row in enumerate(worksheet.iter_rows(values_only=True), 1):
                if row_num == 1:  # Skip header
                    continue
                if row_num > 10:  # Limit sample size
                    break
                
                employee_count += 1
                
                # Try to find email in the row
                for cell in row:
                    if cell and "@" in str(cell):
                        sample_emails.append(str(cell))
                        break
            
            workbook.close()
            
            preview = f"**Recipients:** {employee_count} employees"
            if sample_emails:
                preview += f"\n**Sample emails:** {', '.join(sample_emails[:3])}"
                if len(sample_emails) > 3:
                    preview += f" (and {len(sample_emails) - 3} more)"
            
            return preview
            
        except Exception as e:
            logger.error(f"Error reading employee file: {e}")
            return f"Found employee data file: {discovered_files['employee_data'][0]['name']} (unable to preview recipients)"
    
    async def execute_with_confirmation(self, command: str, selected_files: Dict[str, Dict[str, Any]], token: str, user_confirmed: bool = False) -> str:
        """Execute the command with the selected files"""
        
        if not user_confirmed:
            return "❌ Action cancelled - user did not confirm"
        
        try:
            # Import tool modules
            from tools.email_tools import EmailTools
            from tools.document_tools import DocumentTools
            from tools.excel_tools import ExcelTools
            from tools.file_tools import FileTools
            
            email_tools = EmailTools(self.client, self.config)
            document_tools = DocumentTools(self.client, self.config)
            excel_tools = ExcelTools(self.client, self.config)
            file_tools = FileTools(self.client, self.config)
            
            results = []
            results.append("🚀 **Executing confirmed action...**\n")
            
            # Process employee data if available
            if "employee_data" in selected_files:
                employee_file = selected_files["employee_data"]["path"]
                
                # Upload and process Excel
                excel_result = await excel_tools.process_excel_data({
                    "token": token,
                    "file_path": employee_file,
                    "letter_type_id": "experience_letter"  # Default, could be determined from command
                })
                results.append(f"✅ **Employee Data Processed:** {excel_result}\n")
            
            # Upload template if available
            if "templates" in selected_files:
                template_file = selected_files["templates"]["path"]
                
                template_result = await document_tools.upload_template({
                    "token": token,
                    "template_path": template_file,
                    "name": f"Template from {selected_files['templates']['name']}"
                })
                results.append(f"✅ **Template Uploaded:** {template_result}\n")
            
            # Upload signature if available
            if "signatures" in selected_files:
                signature_file = selected_files["signatures"]["path"]
                
                signature_result = await file_tools.upload_file_to_dochub({
                    "token": token,
                    "file_path": signature_file,
                    "file_type": "signature"
                })
                results.append(f"✅ **Signature Uploaded:** {signature_result}\n")
            
            # Send emails if employee data is available
            if "employee_data" in selected_files:
                employee_file = selected_files["employee_data"]["path"]
                
                email_result = await email_tools.send_bulk_emails({
                    "token": token,
                    "excel_file_path": employee_file,
                    "letter_type_id": "experience_letter",
                    "template_id": "default",
                    "subject": "Experience Letter",
                    "content": "Please find your experience letter attached."
                })
                results.append(f"✅ **Emails Sent:** {email_result}\n")
            
            results.append("🎉 **Action completed successfully!**")
            return "\n".join(results)
            
        except Exception as e:
            logger.error(f"Error executing confirmed action: {str(e)}")
            return f"❌ **Error executing action:** {str(e)}"
