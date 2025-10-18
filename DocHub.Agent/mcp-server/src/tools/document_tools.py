"""
Document tools for DocHub MCP Server
"""

import json
from typing import Dict, Any, List
from mcp.types import Tool, TextContent
from clients.dochub_client import DocHubClient
from utils.config import Config
from utils.logger import setup_logger

logger = setup_logger(__name__)

class DocumentTools:
    """MCP tools for document operations"""
    
    def __init__(self, dochub_client: DocHubClient, config: Config):
        self.client = dochub_client
        self.config = config
    
    def get_tools(self) -> Dict[str, Tool]:
        """Get all document tools"""
        return {
            "generate_documents": Tool(
                name="generate_documents",
                description="Generate documents from template with employee data",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "template_id": {"type": "string", "description": "Document template ID"},
                        "excel_upload_id": {"type": "string", "description": "Excel upload ID with employee data"},
                        "signature_id": {"type": "string", "description": "Signature ID (optional)"},
                        "processing_options": {"type": "object", "description": "Document processing options (optional)"}
                    },
                    "required": ["token", "template_id", "excel_upload_id"]
                }
            ),
            "list_templates": Tool(
                name="list_templates",
                description="List available document templates",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"}
                    },
                    "required": ["token"]
                }
            ),
            "upload_template": Tool(
                name="upload_template",
                description="Upload a new document template",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "template_path": {"type": "string", "description": "Path to template file (.docx)"},
                        "name": {"type": "string", "description": "Template name"},
                        "description": {"type": "string", "description": "Template description (optional)"}
                    },
                    "required": ["token", "template_path", "name"]
                }
            ),
            "get_letter_types": Tool(
                name="get_letter_types",
                description="Get available letter types/tabs",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"}
                    },
                    "required": ["token"]
                }
            )
        }
    
    async def generate_documents(self, args: Dict[str, Any]) -> str:
        """Generate documents from template"""
        try:
            token = args["token"]
            template_id = args["template_id"]
            excel_upload_id = args["excel_upload_id"]
            signature_id = args.get("signature_id")
            processing_options = args.get("processing_options", {})
            
            # Prepare document generation data
            doc_data = {
                "templateId": template_id,
                "excelUploadId": excel_upload_id,
                "signatureId": signature_id,
                "processingOptions": processing_options
            }
            
            result = await self.client.generate_document(token, doc_data)
            
            document_id = result.get("id", "unknown")
            status = result.get("status", "unknown")
            
            return f"Document generation initiated. Document ID: {document_id}, Status: {status}"
            
        except Exception as e:
            logger.error(f"Error generating documents: {str(e)}")
            return f"Error generating documents: {str(e)}"
    
    async def list_templates(self, args: Dict[str, Any]) -> str:
        """List available templates"""
        try:
            token = args["token"]
            
            result = await self.client.get_templates(token)
            
            if isinstance(result, list):
                templates_summary = f"Found {len(result)} templates:\n"
                for template in result:
                    templates_summary += f"- {template.get('name', 'Unnamed')} (ID: {template.get('id', 'unknown')})\n"
                    if template.get('description'):
                        templates_summary += f"  Description: {template.get('description')}\n"
                return templates_summary
            else:
                return f"Templates: {result}"
            
        except Exception as e:
            logger.error(f"Error listing templates: {str(e)}")
            return f"Error listing templates: {str(e)}"
    
    async def upload_template(self, args: Dict[str, Any]) -> str:
        """Upload document template"""
        try:
            token = args["token"]
            template_path = args["template_path"]
            name = args["name"]
            description = args.get("description", "")
            
            # Upload template file
            result = await self.client.upload_template(token, template_path)
            
            template_id = result.get("id", "unknown")
            
            return f"Template uploaded successfully. Template ID: {template_id}, Name: {name}"
            
        except Exception as e:
            logger.error(f"Error uploading template: {str(e)}")
            return f"Error uploading template: {str(e)}"
    
    async def get_letter_types(self, args: Dict[str, Any]) -> str:
        """Get available letter types"""
        try:
            token = args["token"]
            
            result = await self.client.get_tabs(token)
            
            if isinstance(result, list):
                types_summary = f"Found {len(result)} letter types:\n"
                for letter_type in result:
                    types_summary += f"- {letter_type.get('name', 'Unnamed')} (ID: {letter_type.get('id', 'unknown')})\n"
                    if letter_type.get('description'):
                        types_summary += f"  Description: {letter_type.get('description')}\n"
                return types_summary
            else:
                return f"Letter types: {result}"
            
        except Exception as e:
            logger.error(f"Error getting letter types: {str(e)}")
            return f"Error getting letter types: {str(e)}"

