"""
Dashboard tools for DocHub MCP Server
"""

import json
from typing import Dict, Any, List
from mcp.types import Tool, TextContent
from clients.dochub_client import DocHubClient
from utils.config import Config
from utils.logger import setup_logger

logger = setup_logger(__name__)

class DashboardTools:
    """MCP tools for dashboard and analytics operations"""
    
    def __init__(self, dochub_client: DocHubClient, config: Config):
        self.client = dochub_client
        self.config = config
    
    def get_tools(self) -> Dict[str, Tool]:
        """Get all dashboard tools"""
        return {
            "get_dashboard_data": Tool(
                name="get_dashboard_data",
                description="Get dashboard data and statistics",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"}
                    },
                    "required": ["token"]
                }
            ),
            "get_analytics": Tool(
                name="get_analytics",
                description="Get analytics and reporting data",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "date_range": {"type": "string", "description": "Date range for analytics (optional)"}
                    },
                    "required": ["token"]
                }
            ),
            "get_signatures": Tool(
                name="get_signatures",
                description="Get user's signature list",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"}
                    },
                    "required": ["token"]
                }
            ),
            "upload_signature": Tool(
                name="upload_signature",
                description="Upload signature image",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "signature_path": {"type": "string", "description": "Path to signature image file"}
                    },
                    "required": ["token", "signature_path"]
                }
            )
        }
    
    async def get_dashboard_data(self, args: Dict[str, Any]) -> str:
        """Get dashboard data"""
        try:
            token = args["token"]
            
            result = await self.client.get_dashboard_data(token)
            
            if isinstance(result, dict):
                dashboard_summary = "Dashboard Data:\n"
                
                # Common dashboard metrics
                if 'totalDocuments' in result:
                    dashboard_summary += f"Total Documents: {result['totalDocuments']}\n"
                if 'totalEmails' in result:
                    dashboard_summary += f"Total Emails: {result['totalEmails']}\n"
                if 'totalUsers' in result:
                    dashboard_summary += f"Total Users: {result['totalUsers']}\n"
                if 'recentActivity' in result:
                    dashboard_summary += f"Recent Activity: {len(result['recentActivity'])} items\n"
                
                # Add any other metrics
                for key, value in result.items():
                    if key not in ['totalDocuments', 'totalEmails', 'totalUsers', 'recentActivity']:
                        dashboard_summary += f"{key}: {value}\n"
                
                return dashboard_summary
            else:
                return f"Dashboard data: {result}"
            
        except Exception as e:
            logger.error(f"Error getting dashboard data: {str(e)}")
            return f"Error getting dashboard data: {str(e)}"
    
    async def get_analytics(self, args: Dict[str, Any]) -> str:
        """Get analytics data"""
        try:
            token = args["token"]
            date_range = args.get("date_range")
            
            result = await self.client.get_analytics(token)
            
            if isinstance(result, dict):
                analytics_summary = "Analytics Data:\n"
                
                # Common analytics metrics
                if 'emailStats' in result:
                    email_stats = result['emailStats']
                    analytics_summary += f"Email Statistics:\n"
                    analytics_summary += f"  Sent: {email_stats.get('sent', 0)}\n"
                    analytics_summary += f"  Failed: {email_stats.get('failed', 0)}\n"
                    analytics_summary += f"  Pending: {email_stats.get('pending', 0)}\n"
                
                if 'documentStats' in result:
                    doc_stats = result['documentStats']
                    analytics_summary += f"Document Statistics:\n"
                    analytics_summary += f"  Generated: {doc_stats.get('generated', 0)}\n"
                    analytics_summary += f"  Templates: {doc_stats.get('templates', 0)}\n"
                
                # Add any other metrics
                for key, value in result.items():
                    if key not in ['emailStats', 'documentStats']:
                        analytics_summary += f"{key}: {value}\n"
                
                return analytics_summary
            else:
                return f"Analytics data: {result}"
            
        except Exception as e:
            logger.error(f"Error getting analytics: {str(e)}")
            return f"Error getting analytics: {str(e)}"
    
    async def get_signatures(self, args: Dict[str, Any]) -> str:
        """Get user's signatures"""
        try:
            token = args["token"]
            
            result = await self.client.list_signatures(token)
            
            if isinstance(result, list):
                signatures_summary = f"Found {len(result)} signatures:\n"
                for signature in result:
                    signature_id = signature.get('id', 'unknown')
                    signature_name = signature.get('name', 'Unnamed')
                    created_at = signature.get('createdAt', 'unknown')
                    
                    signatures_summary += f"- {signature_name} (ID: {signature_id}, Created: {created_at})\n"
                
                return signatures_summary
            else:
                return f"Signatures: {result}"
            
        except Exception as e:
            logger.error(f"Error getting signatures: {str(e)}")
            return f"Error getting signatures: {str(e)}"
    
    async def upload_signature(self, args: Dict[str, Any]) -> str:
        """Upload signature image"""
        try:
            token = args["token"]
            signature_path = args["signature_path"]
            
            # Check if file exists
            if not Path(signature_path).exists():
                return f"Error: Signature file not found at {signature_path}"
            
            # Check file type
            if not self.config.is_allowed_file_type(signature_path):
                return f"Error: File type not allowed. Allowed types: {', '.join(self.config.ALLOWED_FILE_TYPES)}"
            
            # Upload signature
            result = await self.client.upload_signature(token, signature_path)
            
            signature_id = result.get("id", "unknown")
            signature_name = Path(signature_path).name
            
            return f"Signature uploaded successfully. Signature ID: {signature_id}, Name: {signature_name}"
            
        except Exception as e:
            logger.error(f"Error uploading signature: {str(e)}")
            return f"Error uploading signature: {str(e)}"

